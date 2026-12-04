using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using WebGLFile = FrostweepGames.Plugins.WebGLFileBrowser.File;
using WebGLFileInfo = FrostweepGames.Plugins.WebGLFileBrowser.FileInfo;
using Debug = UnityEngine.Debug;

/// <summary>
/// Uploads real models the way the upload dialog does (<see cref="ModelUploadManager"/>): the picked files go to
/// <see cref="AssetManager.PrepareAssetFromFiles"/>, a frame passes, then <see cref="AssetManager.BuildPreparedAssetCoroutine"/>
/// builds it over frames (<see cref="AssetManager.BuildPreparedAsset"/> on older commits).
/// Every model gets screenshots and stats in TestResults/ModelUpload/&lt;run&gt;/report.html
/// (menu Tools > Model Upload Tests > Open Latest Report).
/// With a server set (Tools > Model Upload Tests > Server Round Trip, e.g. https://dtwin.rqa.cz) each model then also goes
/// through it: uploaded into a new project of the test account the way the editor saves it, opened from there again the
/// way a project is opened (list, download, build), compared with the uploaded model, and the project is deleted.
/// </summary>
/// <remarks>
/// Play mode, because the managers are MonoBehaviour singletons set up in Awake and the loaded model is rendered.
/// With the WebGL build target active the editor loads models synchronously, like the browser does.
/// </remarks>
public class ModelUploadTests {

    // Our biggest real model (Ústí–Bílina) is about 3 km across. Much bigger means broken numbers, e.g. decimal commas
    const float MaxPlausibleSizeMeters = 50000f;

    const string FileLoadingManagerPrefabPath = "Assets/_Features/Utilities/AssetManagement/ModelAssets/FileLoadingManager/FileLoadingManager.prefab";

    GameObject _managersRoot;
    ModelAsset _asset;
    string _createdHashFolder;
    readonly List<string> _warnings = new List<string>();
    readonly List<string> _errors = new List<string>();

    public static IEnumerable<TestModelCatalog.ModelCase> StandardCases() => TestModelCatalog.Standard();
    public static IEnumerable<TestModelCatalog.ModelCase> HeavyCases() => TestModelCatalog.Heavy();

    [OneTimeSetUp]
    public void OneTimeSetUp() => ModelUploadReport.BeginRun();

    [OneTimeTearDown]
    public void OneTimeTearDown() => Debug.Log($"[ModelUploadTests] Report: {Path.Combine(ModelUploadReport.RunFolder, "report.html")}");

    [SetUp]
    public void SetUp() {
        if (TestServer.Enabled && !TestServer.HasCredentials) {
            Assert.Fail($"The tests go through {TestServer.Url}, but there's no test account: set it with " +
                "Tools > Model Upload Tests > Server Round Trip (or DT_TEST_SERVER_USER / DT_TEST_SERVER_PASSWORD)");
        }

        _managersRoot = new GameObject("ModelUploadTests Managers");

#if UNITY_EDITOR
        // The prefab holds the allowed extension lists the app uses
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(FileLoadingManagerPrefabPath);
        Assert.IsNotNull(prefab, $"Missing {FileLoadingManagerPrefabPath}");
        UnityEngine.Object.Instantiate(prefab, _managersRoot.transform);
#else
        Assert.Ignore("The upload tests run in the editor only.");
#endif

        var container = new GameObject("AssetContainer");
        container.transform.SetParent(_managersRoot.transform);
        var assetManager = new GameObject("AssetManager").AddComponent<AssetManager>();
        assetManager.transform.SetParent(_managersRoot.transform);
        assetManager.AssetContainer = container;

        Assert.AreSame(assetManager, AssetManager.Instance, "AssetManager singleton wasn't replaced");
        Assert.IsNotNull(FileLoadingManager.Instance, "FileLoadingManager singleton missing");

        if (TestServer.Enabled) {
            _server = new GameObject("ServerCommunicationManager").AddComponent<ServerCommunicationManager>();
            _server.transform.SetParent(_managersRoot.transform);
            _server.serverUrl = TestServer.Url;
            Assert.AreSame(_server, ServerCommunicationManager.Instance, "ServerCommunicationManager singleton wasn't replaced");
        }

        _warnings.Clear();
        _errors.Clear();
        Application.logMessageReceived += OnLog;
    }

    [UnityTearDown]
    public IEnumerator TearDown() {
        Application.logMessageReceived -= OnLog;

        // A test that stopped half way may have left its project on the server
        yield return DeleteServerProject();
        _server = null;

        if (_asset != null) UnityEngine.Object.DestroyImmediate(_asset.gameObject);
        _asset = null;
        if (_downloadedModel != null) UnityEngine.Object.DestroyImmediate(_downloadedModel);
        _downloadedModel = null;
        if (_managersRoot != null) UnityEngine.Object.DestroyImmediate(_managersRoot);

        if (_downloadFolder != null && Directory.Exists(_downloadFolder)) {
            try { Directory.Delete(_downloadFolder, true); } catch (Exception e) { Debug.LogWarning($"Couldn't delete {_downloadFolder}: {e.Message}"); }
        }
        _downloadFolder = null;

        // Delete the copy in persistentDataPath only if this test made it (it may be a real cached upload otherwise)
        if (_createdHashFolder != null && Directory.Exists(_createdHashFolder)) {
            try { Directory.Delete(_createdHashFolder, true); } catch (Exception e) { Debug.LogWarning($"Couldn't delete {_createdHashFolder}: {e.Message}"); }
        }
        _createdHashFolder = null;

        // Free the meshes and textures before the next model
        yield return Resources.UnloadUnusedAssets();
        GC.Collect();
    }

    void OnLog(string message, string stackTrace, LogType type) {
        if (type == LogType.Warning) {
            // FileLoadingManager creates new loader options for every model, TriLib warns about it every time
            if (message.StartsWith("TriLib: You are creating a new AssetLoaderOptions", StringComparison.Ordinal)) return;
            _warnings.Add(message);
        }
        else if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(message);
    }

    // The timeouts leave room for the upload and download when the tests go through a server
    [UnityTest, Timeout(600000)]
    public IEnumerator UploadModel([ValueSource(nameof(StandardCases))] TestModelCatalog.ModelCase modelCase) {
        yield return Upload(modelCase);
    }

    [UnityTest, Explicit("Big models, run them on purpose"), Category("Heavy"), Timeout(2400000)]
    public IEnumerator UploadHeavyModel([ValueSource(nameof(HeavyCases))] TestModelCatalog.ModelCase modelCase) {
        yield return Upload(modelCase);
    }

    IEnumerator Upload(TestModelCatalog.ModelCase modelCase) {
        if (!modelCase.MainFileExists) {
            Assert.Ignore($"Model not on this machine: {Path.Combine(modelCase.Root, modelCase.FilePatterns[0])} " +
                "(set the folders with Tools > Model Upload Tests > Set Model Folders)");
        }

        List<string> paths = modelCase.ResolveFiles();
        var entry = new ModelUploadReport.Entry {
            Name = modelCase.Name,
            Notes = modelCase.Notes,
            InputFiles = paths.Select(p => p.Substring(modelCase.Root.Length).TrimStart('\\', '/')).ToList(),
        };

        // Same objects the file picker hands over
        WebGLFile[] files = paths.Select(ToWebGLFile).ToArray();
        entry.InputMB = files.Sum(f => (double)f.data.Length) / (1024 * 1024);

        string hashFolder = Path.Combine(Application.persistentDataPath, Md5(files[0].data));
        if (!Directory.Exists(hashFolder)) _createdHashFolder = hashFolder;

        GC.Collect();
        long memoryBefore = Profiler.GetTotalAllocatedMemoryLong();

        var watch = Stopwatch.StartNew();
        // PrepareAssetFromFiles / BuildPreparedAsset only exist since "Free model file bytes before TriLib parses the model".
        // Called by reflection so the tests also compile and run on older commits, which upload in one step
        MethodInfo prepareMethod = typeof(AssetManager).GetMethod("PrepareAssetFromFiles");
        MethodInfo buildMethod = typeof(AssetManager).GetMethod("BuildPreparedAsset");
        bool twoSteps = prepareMethod != null && buildMethod != null;

        object prepared = null;
        if (twoSteps) {
            try {
                prepared = prepareMethod.Invoke(AssetManager.Instance, new object[] { files });
            } catch (Exception e) {
                entry.Failure = "PrepareAssetFromFiles threw: " + Unwrap(e).Message;
                Debug.LogException(Unwrap(e));
            }
            entry.PrepareSeconds = watch.Elapsed.TotalSeconds;

            // Like ModelUploadManager: the bytes are released and a frame passes before the parse
            files = null;
            yield return null;

            BeginBuildMemory();
            watch.Restart();
            // Since "Loading screen status": the upload builds the model over frames (TriLib coroutines), test that path
            MethodInfo buildCoroutineMethod = typeof(AssetManager).GetMethod("BuildPreparedAssetCoroutine");
            if (buildCoroutineMethod != null) {
                entry.Notes += " [built over frames: BuildPreparedAssetCoroutine]";
                IEnumerator build = null;
                if (prepared != null) {
                    Action<ModelAsset> done = asset => _asset = asset;
                    build = (IEnumerator)buildCoroutineMethod.Invoke(AssetManager.Instance, new object[] { prepared, done });
                }
                // Run by hand (nested coroutines too) to catch its exceptions and see every frame's allocations
                var stack = new Stack<IEnumerator>();
                if (build != null) stack.Push(build);
                while (stack.Count > 0) {
                    object current;
                    try {
                        if (!stack.Peek().MoveNext()) {
                            stack.Pop();
                            continue;
                        }
                        current = stack.Peek().Current;
                    } catch (Exception e) {
                        entry.Failure = "BuildPreparedAssetCoroutine threw: " + e.Message;
                        Debug.LogException(e);
                        break;
                    }
                    if (current is IEnumerator nested) {
                        stack.Push(nested);
                        continue;
                    }
                    yield return current;
                    TrackPeakFrameAllocation();
                }
            } else {
                try {
                    if (prepared != null) _asset = (ModelAsset)buildMethod.Invoke(AssetManager.Instance, new object[] { prepared, null });
                } catch (Exception e) {
                    entry.Failure = "BuildPreparedAsset threw: " + Unwrap(e).Message;
                    Debug.LogException(Unwrap(e));
                }
            }
        } else {
            entry.Notes += " [one-step upload: CreateNewAssetFromFiles]";
            BeginBuildMemory();
            try {
                _asset = AssetManager.Instance.CreateNewAssetFromFiles(files);
            } catch (Exception e) {
                entry.Failure = "CreateNewAssetFromFiles threw: " + e.Message;
                Debug.LogException(e);
            }
            files = null;
        }
        entry.BuildSeconds = watch.Elapsed.TotalSeconds;
        entry.MemoryDeltaMB = (Profiler.GetTotalAllocatedMemoryLong() - memoryBefore) / (1024.0 * 1024.0);
        entry.NativeRetainedMB = (Profiler.GetTotalAllocatedMemoryLong() - _nativeBeforeBuild) / MB;

        // On WebGL the garbage collector only runs between frames, so all C# memory allocated in a frame is in the heap
        // at once at its end. The frame that allocated most (the parse, the whole build without coroutines) is the upload's peak
        yield return null;
        TrackPeakFrameAllocation();
        entry.ParseAllocatedMB = _allocatedInFrame.Valid ? _peakFrameAllocation / MB : -1;
        _allocatedInFrame.Dispose();
        GC.Collect();
        entry.ManagedRetainedMB = (Profiler.GetMonoUsedSizeLong() - _managedBeforeBuild) / MB;

        entry.Loaded = _asset != null;
        if (!entry.Loaded && entry.Failure == null)
            entry.Failure = twoSteps && prepared == null ? "No main model in the selection." : "The model didn't load (the upload returned null).";

        Bounds bounds = default;
        bool hasBounds = false;
        if (_asset != null) {
            CollectStats(_asset.gameObject, entry);
            hasBounds = FileLoadingManager.TryCalculateBounds(_asset.gameObject, out bounds);
            entry.BoundsSize = hasBounds ? bounds.size : Vector3.zero;

            _asset.gameObject.SetActive(true);
            try {
                ModelUploadReport.TakeScreenshots(_asset.gameObject, entry);
            } catch (Exception e) {
                Debug.LogWarning($"Screenshot failed: {e.Message}");
            }
            _asset.gameObject.SetActive(false);
        }

        if (TestServer.Enabled && _asset != null) yield return ServerRoundTrip(modelCase, entry);

        entry.Warnings.AddRange(_warnings);
        entry.Errors.AddRange(_errors);
        ModelUploadReport.Add(entry);

        // Checks. Logged errors fail the test too (Unity Test Framework does that on its own)
        Assert.IsTrue(entry.Loaded, entry.Failure);
        var problems = new List<string>();
        if (entry.Renderers == 0) problems.Add("no renderers");
        if (entry.Vertices == 0) problems.Add("no vertices");
        if (!hasBounds) problems.Add("no bounds");
        else if (!IsFinite(bounds.size) || !IsFinite(bounds.center)) problems.Add($"bounds not finite ({bounds})");
        else if (bounds.size.sqrMagnitude <= 0f) problems.Add("bounds have zero size");
        else if (MaxComponent(bounds.size) > MaxPlausibleSizeMeters)
            problems.Add($"model is {MaxComponent(bounds.size) / 1000f:N0} km across, the coordinates were probably misread (decimal commas?)");
        if (modelCase.ExpectTextures && entry.Textures == 0) problems.Add("no textures on materials, but the selection has some");

        if (entry.ServerTested) {
            if (!entry.ServerLoaded) {
                problems.Add($"through {TestServer.Url}: {entry.ServerFailure}");
            } else {
                if (entry.DownloadedFiles != entry.UploadedFiles)
                    problems.Add($"uploaded {entry.UploadedFiles} files to the server, it lists {entry.DownloadedFiles}");
                if (entry.ServerVertices != entry.Vertices || entry.ServerTriangles != entry.Triangles)
                    problems.Add($"the model opened from the server has {entry.ServerVertices:N0} vertices / {entry.ServerTriangles:N0} triangles, " +
                        $"the uploaded one {entry.Vertices:N0} / {entry.Triangles:N0}");
                if (entry.ServerTextures != entry.Textures)
                    problems.Add($"the model opened from the server has {entry.ServerTextures} textures, the uploaded one {entry.Textures}");
            }
        }

        if (problems.Count > 0) Assert.Fail($"{modelCase.Name}: {string.Join("; ", problems)}");
    }

    #region Server round trip

    ServerCommunicationManager _server;
    string _serverProject;     // the test's project on the server, deleted in TearDown if the round trip didn't get to it
    string _downloadFolder;    // persistentDataPath/<server hash>, where the download is written
    GameObject _downloadedModel;

    /// <summary>
    /// Uploads the loaded model to <see cref="TestServer.Url"/> into a new project, opens it from there again and
    /// deletes the project. Fills the server columns of the report; a failure is in <c>entry.ServerFailure</c>.
    /// </summary>
    IEnumerator ServerRoundTrip(TestModelCatalog.ModelCase modelCase, ModelUploadReport.Entry entry) {
        entry.ServerTested = true;
        string localHash = _asset.FileHash;
        // The server stores the files under another hash than the local copy, so the download is written to a folder
        // of its own (persistentDataPath/<hash>) instead of over the uploaded files or a real cached upload
        string serverHash = "e2e" + localHash;

        bool done = false, ok = false;
        string message = null;

        // 1. Log in (the session cookie is kept for the next requests) and make a project for this model
        _server.Login(TestServer.User, TestServer.Password, (success, text) => { ok = success; message = text; done = true; });
        yield return new WaitUntil(() => done);
        if (!ok) {
            entry.ServerFailure = $"Login as {TestServer.User} failed: {message}";
            yield break;
        }

        string projectName = $"e2e_{ModelUploadReport.Sanitize(modelCase.Name)}_{DateTime.Now:yyyyMMdd_HHmmss}";
        done = false;
        _server.CreateProject(projectName, Guid.NewGuid().ToString(), (success, text) => { ok = success; message = text; done = true; });
        yield return new WaitUntil(() => done);
        if (!ok) {
            entry.ServerFailure = $"Creating the project {projectName} failed: {message}";
            yield break;
        }
        _serverProject = projectName;
        entry.ServerProject = projectName;

        // 2. Upload like AssetManager.UploadQueuedModels on save: every file of the model's folder, one request at a time
        List<string> localFiles = FileLoadingManager.Instance.GetAllFilesForAsset(localHash);
        entry.UploadedFiles = localFiles.Count;
        entry.UploadMB = localFiles.Sum(p => new FileInfo(p).Length) / MB;
        var watch = Stopwatch.StartNew();
        foreach (string path in localFiles) {
            done = false;
            _server.UploadFileToServer(path, Path.GetFileName(path), projectName, serverHash, success => { ok = success; done = true; });
            yield return new WaitUntil(() => done);
            if (!ok) {
                entry.ServerFailure = $"Uploading {Path.GetFileName(path)} failed";
                yield break;
            }
        }
        entry.UploadSeconds = watch.Elapsed.TotalSeconds;

        // 3. Free the uploaded model, only the one from the server is in memory while it's built
        UnityEngine.Object.DestroyImmediate(_asset.gameObject);
        _asset = null;
        yield return Resources.UnloadUnusedAssets();
        GC.Collect();

        // 4. Download like AssetManager.DownloadAssetCoroutine: list the files, request them all at once, write them to disk
        _downloadFolder = Path.Combine(Application.persistentDataPath, serverHash);
        if (Directory.Exists(_downloadFolder)) Directory.Delete(_downloadFolder, true);

        watch.Restart();
        List<string> fileNames = null;
        done = false;
        _server.ListFilesForAsset(projectName, serverHash, files => { fileNames = files; done = true; });
        yield return new WaitUntil(() => done);
        if (fileNames == null || fileNames.Count == 0) {
            entry.ServerFailure = "The server lists no files for the uploaded model";
            yield break;
        }
        entry.DownloadedFiles = fileNames.Count;

        int remaining = fileNames.Count;
        long downloadedBytes = 0;
        var failedFiles = new List<string>();
        foreach (string name in fileNames) {
            string fileName = name;
            _server.DownloadFileFromServer(projectName, serverHash, fileName, data => {
                if (data == null) {
                    failedFiles.Add(fileName);
                } else {
                    downloadedBytes += data.Length;
                    string ext = Path.GetExtension(fileName).ToLower();
                    if (ext == ".obj") FileLoadingManager.Instance.CreateOBJFromBytes(serverHash, fileName, data);
                    else if (ext == ".mtl") FileLoadingManager.Instance.CreateMTLFromBytes(serverHash, fileName, data);
                    else FileLoadingManager.Instance.CreateTextureFromBytes(serverHash, fileName, data);
                }
                remaining--;
            });
        }
        yield return new WaitUntil(() => remaining == 0);
        entry.DownloadSeconds = watch.Elapsed.TotalSeconds;
        entry.DownloadMB = downloadedBytes / MB;
        if (failedFiles.Count > 0) {
            entry.ServerFailure = $"Downloading failed: {string.Join(", ", failedFiles)}";
            yield break;
        }

        // 5. Build it like opening the project
        GC.Collect();
        watch.Restart();
        GameObject built = null;
        yield return RunCatching(FileLoadingManager.Instance.BuildFromDownloadedFilesCoroutine(serverHash, modelCase.Name, go => built = go), e => {
            entry.ServerFailure = "BuildFromDownloadedFilesCoroutine threw: " + e.Message;
            Debug.LogException(e);
        });
        entry.ServerBuildSeconds = watch.Elapsed.TotalSeconds;
        _downloadedModel = built;

        if (built == null) {
            if (entry.ServerFailure == null) entry.ServerFailure = "The model downloaded from the server didn't load.";
        } else {
            entry.ServerLoaded = true;
            var stats = new ModelUploadReport.Entry();
            CollectStats(built, stats);
            entry.ServerVertices = stats.Vertices;
            entry.ServerTriangles = stats.Triangles;
            entry.ServerTextures = stats.Textures;
        }

        // 6. Remove the project (unless it's kept to look at)
        yield return DeleteServerProject();
    }

    IEnumerator DeleteServerProject() {
        if (_serverProject == null) yield break;
        string projectName = _serverProject;
        _serverProject = null;

        if (TestServer.KeepProjects) {
            Debug.Log($"[ModelUploadTests] Kept the project '{projectName}' on {TestServer.Url}");
            yield break;
        }
        if (_server == null) {
            Debug.LogWarning($"[ModelUploadTests] Couldn't delete the project '{projectName}' on {TestServer.Url}, delete it by hand");
            yield break;
        }

        bool done = false;
        _server.DeleteProject(projectName, (ok, text) => {
            if (!ok) Debug.LogWarning($"[ModelUploadTests] Deleting the project '{projectName}' on {TestServer.Url} failed: {text}");
            done = true;
        });
        float start = Time.realtimeSinceStartup;
        yield return new WaitUntil(() => done || Time.realtimeSinceStartup - start > 60f);
    }

    /// <summary>
    /// Runs a coroutine and the ones it yields by hand, so an exception in it goes to <paramref name="onError"/> and the
    /// test still writes its report, instead of the test ending on the spot.
    /// </summary>
    static IEnumerator RunCatching(IEnumerator routine, Action<Exception> onError) {
        var stack = new Stack<IEnumerator>();
        stack.Push(routine);
        while (stack.Count > 0) {
            object current;
            try {
                if (!stack.Peek().MoveNext()) {
                    stack.Pop();
                    continue;
                }
                current = stack.Peek().Current;
            } catch (Exception e) {
                onError(e);
                yield break;
            }
            if (current is IEnumerator nested) {
                stack.Push(nested);
                continue;
            }
            yield return current;
        }
    }

    #endregion

    static void CollectStats(GameObject model, ModelUploadReport.Entry entry) {
        var renderers = model.GetComponentsInChildren<Renderer>(true);
        var meshes = new HashSet<Mesh>();
        var materials = new HashSet<Material>();
        var textures = new HashSet<Texture>();

        foreach (var r in renderers) {
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
            else if (r.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
            if (mesh != null) meshes.Add(mesh);
            foreach (var m in r.sharedMaterials) if (m != null) materials.Add(m);
        }

        foreach (var mesh in meshes) {
            entry.Vertices += mesh.vertexCount;
            entry.SubMeshes += mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) {
                if (mesh.GetTopology(i) == MeshTopology.Triangles) entry.Triangles += (long)mesh.GetIndexCount(i) / 3;
            }
        }

        foreach (var m in materials) {
            if (m.HasProperty("_MainTex") && IsModelTexture(m.mainTexture)) entry.MaterialsWithMainTexture++;
            foreach (int id in m.GetTexturePropertyNameIDs()) {
                Texture t = m.GetTexture(id);
                if (IsModelTexture(t)) textures.Add(t);
            }
        }

        entry.Renderers = renderers.Length;
        entry.Meshes = meshes.Count;
        entry.Materials = materials.Count;
        entry.Textures = textures.Count;
        entry.TextureNames = textures.Select(t => $"{t.name} ({t.width}×{t.height})").OrderBy(n => n).ToList();
    }

    // TriLib fills empty material slots with its own 16x16 placeholders (TriLibWhite, TriLibBlack, TriLibBump, ...)
    static bool IsModelTexture(Texture t) => t != null && !t.name.StartsWith("TriLib", StringComparison.Ordinal);

    static WebGLFile ToWebGLFile(string path) {
        // Same as FileBrowserManager.ShowEditorLoadDialog
        byte[] data = File.ReadAllBytes(path);
        return new WebGLFile {
            fileInfo = new WebGLFileInfo {
                extension = Path.GetExtension(path),
                name = Path.GetFileNameWithoutExtension(path),
                fullName = Path.GetFileName(path),
                path = path,
                length = data.Length,
                size = data.Length
            },
            data = data
        };
    }

    // Same hash as AssetManager.GetFileHash, to know which persistentDataPath folder the upload writes to
    static string Md5(byte[] data) {
        using (var md5 = MD5.Create()) return BitConverter.ToString(md5.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    const double MB = 1024.0 * 1024.0;
    long _nativeBeforeBuild;
    long _managedBeforeBuild;
    Unity.Profiling.ProfilerRecorder _allocatedInFrame;
    long _peakFrameAllocation;

    // Right before the model is built: the file bytes are already released (or still held, on older commits)
    void BeginBuildMemory() {
        GC.Collect();
        _managedBeforeBuild = Profiler.GetMonoUsedSizeLong();
        _nativeBeforeBuild = Profiler.GetTotalAllocatedMemoryLong();
        _allocatedInFrame = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
        _peakFrameAllocation = 0;
    }

    // Call after each frame of the build, the recorder holds the frame before
    void TrackPeakFrameAllocation() {
        if (_allocatedInFrame.Valid) _peakFrameAllocation = Math.Max(_peakFrameAllocation, _allocatedInFrame.LastValue);
    }

    static Exception Unwrap(Exception e) => e is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : e;

    static float MaxComponent(Vector3 v) => Mathf.Max(v.x, Mathf.Max(v.y, v.z));

    static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                                          float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
}
