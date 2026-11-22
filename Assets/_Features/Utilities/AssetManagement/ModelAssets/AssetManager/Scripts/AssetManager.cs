using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

public class AssetManager : Singleton<AssetManager> {
    /// <summary>
    /// Creates _assets from uploaded models for easier upload and download
    /// </summary>

    public GameObject AssetContainer; // Parent gameobject for uploaded models
    List<ModelAsset> _assets = new List<ModelAsset>();

    // Models whose files are on the server ("project/hash"): downloaded ones, and ones uploaded since. Not sent again on save.
    readonly HashSet<string> _modelsOnServer = new HashSet<string>();
    // Models waiting for their upload, or being uploaded. Uploaded one file at a time, so only one file is in the heap.
    readonly Queue<(string projectName, string fileHash)> _uploadQueue = new Queue<(string, string)>();
    readonly HashSet<string> _queuedUploads = new HashSet<string>();
    Coroutine _uploadCoroutine;

    public ModelAsset CreateNewAssetFromFile(FrostweepGames.Plugins.WebGLFileBrowser.File file) {
        // Duplication check
        string fileHash = GetFileHash(file.data);
        foreach (var asset in _assets) {
            if (asset.FileHash == fileHash) {
                Debug.Log("Model already uploaded.");
                return asset;
            }
        }

        // New asset creation
        GameObject newAssetGo = FileLoadingManager.Instance.UploadFromWebGLFile(file, fileHash);
        newAssetGo.transform.parent = AssetContainer.transform;
        ModelAsset modelAsset = newAssetGo.AddComponent<ModelAsset>();
        modelAsset.FileName = file.fileInfo.fullName;
        modelAsset.FileHash = fileHash;
        modelAsset.SetModelGameObject(newAssetGo);
        _assets.Add(modelAsset);
        newAssetGo.SetActive(false);

        // Save project state after model upload
        /*
        if(MainManagerBase.Instance is EditorManager editorMan) {
            MessageDisplayManager.Instance.DisplayMessage("Aseet Manager save");
            editorMan.SaveProject();
        }
        */

        return modelAsset;
    }

    /// <summary>
    /// Model files written to disk by <see cref="PrepareAssetFromFiles"/>, ready for <see cref="BuildPreparedAsset"/>.
    /// </summary>
    public class PreparedModelFiles {
        public string FileHash;
        public string FileName;
        public string MainModelPath;
        public ModelAsset ExistingAsset; // The same model was uploaded before, nothing to build
    }

    public ModelAsset CreateNewAssetFromFiles(FrostweepGames.Plugins.WebGLFileBrowser.File[] files, Action<float> onProgress = null) {
        return BuildPreparedAsset(PrepareAssetFromFiles(files), onProgress);
    }

    /// <summary>
    /// First half of <see cref="CreateNewAssetFromFiles"/>: hashes the files and writes them to disk, then releases
    /// their bytes (<c>file.data</c> is null afterwards). Returns null when the selection has no model.
    /// </summary>
    /// <remarks>
    /// On WebGL the garbage collector only runs between frames, so let a frame pass before <see cref="BuildPreparedAsset"/>
    /// to free the bytes before the model is parsed.
    /// </remarks>
    public PreparedModelFiles PrepareAssetFromFiles(FrostweepGames.Plugins.WebGLFileBrowser.File[] files) {
        if (files == null || files.Length == 0) {
            Debug.LogError("No files selected.");
            return null;
        }

        // 1. Find OBJ file NOT ANYMOREEEEE
        // We are looking for any main file
        FrostweepGames.Plugins.WebGLFileBrowser.File mainFile = null;
        foreach (var f in files) {
            print(f.fileInfo.extension.ToLower());
            if (FileLoadingManager.Instance.IsMainModelExtension(f.fileInfo.extension.ToLower())) {
                mainFile = f;
                break;
            }
        }

        if (mainFile == null) {
            Debug.LogError("No main file in selection.");
            return null;
        }

        // 2. Hash based on main file
        string fileHash = GetFileHash(mainFile.data);

        var prepared = new PreparedModelFiles { FileHash = fileHash, FileName = mainFile.fileInfo.fullName };

        // 3. Duplication check
        foreach (var asset in _assets) {
            if (asset.FileHash == fileHash) {
                Debug.Log("Model already uploaded.");
                prepared.ExistingAsset = asset;
                return prepared;
            }
        }

        // 4. Write the full bundle to disk, the model is built from there
        prepared.MainModelPath = FileLoadingManager.Instance.WriteWebGLFiles(files, fileHash);
        return prepared;
    }

    /// <summary>
    /// Second half of <see cref="CreateNewAssetFromFiles"/>: builds and registers the model. Returns null if it failed.
    /// </summary>
    public ModelAsset BuildPreparedAsset(PreparedModelFiles prepared, Action<float> onProgress = null) {
        if (prepared == null) return null;
        if (prepared.ExistingAsset != null) return prepared.ExistingAsset;
        if (prepared.MainModelPath == null) return null;

        GameObject newAssetGo = FileLoadingManager.Instance.BuildModelFromPath(prepared.MainModelPath, onProgress);

        if (newAssetGo == null)
            return null;

        // 5. Register asset
        newAssetGo.transform.parent = AssetContainer.transform;

        ModelAsset modelAsset = newAssetGo.AddComponent<ModelAsset>();
        modelAsset.FileName = prepared.FileName;
        modelAsset.FileHash = prepared.FileHash;
        modelAsset.SetModelGameObject(newAssetGo);

        _assets.Add(modelAsset);
        newAssetGo.SetActive(false);

        print("Created asset with: "+ modelAsset.FileName);
        print("Created asset with: "+ modelAsset.FileHash);

        return modelAsset;
    }

    public ModelAsset FindModelAssetByFileHash(string fileHash) {
        foreach (ModelAsset modelAsset in _assets) {
            if (modelAsset.FileHash == fileHash) return modelAsset;
        }
        print("modelAsset with fileHash " + fileHash + " doesn't exist.");
        return null;
    }

    public void DestroyAsset(ModelAsset modelAsset) {
        print("Trying to destroy model with hash: " + modelAsset.FileHash);
        ModelAsset assetToRemove = FindModelAssetByFileHash(modelAsset.FileHash);
        _assets.Remove(assetToRemove);
        // The server may drop the files of a model the project no longer uses, so a model added again is uploaded again
        _modelsOnServer.Remove(UploadKey(ProjectManager.Instance.SelectedProject.ProjectName, modelAsset.FileHash));
        Destroy(assetToRemove.gameObject);
        Destroy(modelAsset.gameObject);
    }

    public void ClearManager() {
        foreach (ModelAsset modelAsset in _assets) {
            Destroy(modelAsset.gameObject);
        }
        _assets.Clear();
        // The upload queue is kept: saving on exit queues uploads right before the managers are cleared
        _modelsOnServer.Clear();
    }

    #region Helper functions

    string GenerateUniqueID() {
        return Guid.NewGuid().ToString();
    }

    string GetFileHash(byte[] fileData) {
        using (var md5 = MD5.Create()) {
            byte[] hashBytes = md5.ComputeHash(fileData);
            return System.BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        }
    }

    #endregion

    #region Serialization

    public List<SerializableModelAsset> SerializeAssetList() {
        List<SerializableModelAsset> serializableAssets = new List<SerializableModelAsset>();

        foreach (ModelAsset asset in _assets) {
            SerializableModelAsset serializableAsset = new SerializableModelAsset {
                fileHash = asset.FileHash
            };
            serializableAssets.Add(serializableAsset);
        }

        UploadModelsToWeb(ProjectManager.Instance.SelectedProject.ProjectName);

        return serializableAssets;
    }

    /// <summary>
    /// Queues the upload of the project's models that aren't on the server yet. Each model is uploaded once,
    /// one file at a time; a model that failed is tried again on the next save.
    /// </summary>
    public void UploadModelsToWeb(string projectName) {
        foreach (ModelAsset modelAsset in _assets) {
            string key = UploadKey(projectName, modelAsset.FileHash);
            if (_modelsOnServer.Contains(key) || !_queuedUploads.Add(key)) continue;
            _uploadQueue.Enqueue((projectName, modelAsset.FileHash));
        }

        if (_uploadCoroutine == null && _uploadQueue.Count > 0)
            _uploadCoroutine = StartCoroutine(UploadQueuedModels());
    }

    IEnumerator UploadQueuedModels() {
        while (_uploadQueue.Count > 0) {
            var (projectName, fileHash) = _uploadQueue.Peek();
            List<string> pathsToFiles = FileLoadingManager.Instance.GetAllFilesForAsset(fileHash);
            bool allUploaded = pathsToFiles.Count > 0;

            foreach (string path in pathsToFiles) {
                bool done = false;
                bool success = false;
                ServerCommunicationManager.Instance.UploadFileToServer(path, Path.GetFileName(path), projectName, fileHash, ok => {
                    success = ok;
                    done = true;
                });
                yield return new WaitUntil(() => done);

                if (!success) {
                    allUploaded = false;
                    break;
                }
            }

            _uploadQueue.Dequeue();
            string key = UploadKey(projectName, fileHash);
            _queuedUploads.Remove(key);
            if (allUploaded) _modelsOnServer.Add(key);
            else Debug.LogWarning($"Model {fileHash} of project {projectName} was not uploaded, it's tried again on the next save");
        }

        _uploadCoroutine = null;
    }

    static string UploadKey(string projectName, string fileHash) {
        return projectName + "/" + fileHash;
    }


    #endregion

    #region Deseralization

    public void DeserializeAssetList(List<SerializableModelAsset> data, System.Action onComplete = null) {
        StartCoroutine(DeserializeAssetCoroutine(data, onComplete));
    }

    IEnumerator DeserializeAssetCoroutine(List<SerializableModelAsset> data, System.Action onComplete) {
        foreach (SerializableModelAsset serializableAsset in data) {
            bool isDone = false;

            DownloadAsset(
                assetHash: serializableAsset.fileHash,
                projectName: ProjectManager.Instance.SelectedProject.ProjectName,
                onComplete: modelAsset => {
                    if (modelAsset != null) {
                        modelAsset.FileHash = serializableAsset.fileHash;
                    }
                    isDone = true;
                });

            yield return new WaitUntil(() => isDone);
        }

        onComplete?.Invoke();
    }


    ModelAsset DownloadAsset(string assetHash, string projectName, System.Action<ModelAsset> onComplete) {
        // already loaded?
        foreach (var asset in _assets) {
            if (asset.FileHash == assetHash) {
                onComplete(asset);
                return asset;
            }
        }

        StartCoroutine(DownloadAssetCoroutine(assetHash, projectName, onComplete));
        return null;
    }

    IEnumerator DownloadAssetCoroutine(string assetHash, string projectName, System.Action<ModelAsset> onComplete) {
        // 1. Get the list of files associated with this asset hash
        List<string> fileNames = null;
        bool listDone = false;

        ServerCommunicationManager.Instance.ListFilesForAsset(
            projectName,
            assetHash,
            files => {
                fileNames = files;
                listDone = true;
            });

        yield return new WaitUntil(() => listDone);

        if (fileNames == null || fileNames.Count == 0) {
            Debug.LogError($"No files found on server for asset hash: {assetHash}");
            onComplete(null);
            yield break;
        }

        // 2. Track remaining file downloads in a counter
        int remainingDownloads = fileNames.Count;
        bool downloadFailed = false;

        foreach (string fileName in fileNames) {
            ServerCommunicationManager.Instance.DownloadFileFromServer(
                projectName,
                assetHash,
                fileName,
                data => {
                    if (data == null) {
                        Debug.LogError($"Failed to download file payload: {fileName}");
                        downloadFailed = true;
                        remainingDownloads--;
                        return;
                    }

                    // Process and cache the raw bytes based on file type
                    string ext = Path.GetExtension(fileName).ToLower();

                    if (ext == ".obj")
                        FileLoadingManager.Instance.CreateOBJFromBytes(assetHash, fileName, data);
                    else if (ext == ".mtl")
                        FileLoadingManager.Instance.CreateMTLFromBytes(assetHash, fileName, data);
                    else
                        FileLoadingManager.Instance.CreateTextureFromBytes(assetHash, fileName, data);

                    // Decrement counter once caching is secure
                    remainingDownloads--;
                });
        }

        // 3. Wait cleanly until ALL files are written safely to memory
        yield return new WaitUntil(() => remainingDownloads == 0);

        if (downloadFailed) {
            Debug.LogError($"Asset bundle construction aborted due to download failures: {assetHash}");
            onComplete(null);
            yield break;
        }

        // 4. Safe Zone: Construct the GameObject now that all matching files exist locally
        GameObject go = FileLoadingManager.Instance.BuildFromDownloadedFiles(assetHash);
        if (go == null) {
            Debug.LogError($"FileLoadingManager failed to construct model geometry for hash: {assetHash}");
            onComplete(null);
            yield break;
        }

        go.transform.parent = AssetContainer.transform;
        go.SetActive(false);

        ModelAsset modelAsset = go.AddComponent<ModelAsset>();
        modelAsset.FileHash = assetHash;
        // Set filename to the OBJ name so your UI layers display it accurately
        string objFileName = fileNames.Find(f => f.ToLower().EndsWith(".obj")) ?? "Unknown.obj";
        modelAsset.FileName = objFileName;
        modelAsset.SetModelGameObject(go);

        _assets.Add(modelAsset);
        _modelsOnServer.Add(UploadKey(projectName, assetHash)); // Came from the server, no need to upload it on save
        onComplete(modelAsset);
    }


    /// <summary>
    /// Creating the asset gameobject with all data loaded in attached ModelAsset script.
    /// Used in deseralization process.
    /// </summary>
    /// <param name="fileData"></param>
    /// <param name="fileHash"></param>
    /// <param name="onComplete"></param>
    /// <returns></returns>
    ModelAsset CreateNewAssetFromByteArray(byte[] fileData, string fileHash, System.Action<ModelAsset> onComplete) {
        // Use FileLoadingManager to load the model from the byte array
        //     GameObject newAssetGo = FileLoadingManager.Instance.LoadModel(fileData);
        GameObject newAssetGo = null;

        if (newAssetGo == null) {
            Debug.LogError("Failed to load model from data.");
            onComplete(null);
            return null;
        }

        newAssetGo.transform.parent = AssetContainer.transform;

        // Set up the ModelAsset component with necessary properties
        ModelAsset modelAsset = newAssetGo.AddComponent<ModelAsset>();
        modelAsset.FileHash = fileHash;
        modelAsset.SetModelGameObject(newAssetGo);
        _assets.Add(modelAsset);
        newAssetGo.SetActive(false);
        onComplete(modelAsset);
        return modelAsset;
    }

    #endregion

}
