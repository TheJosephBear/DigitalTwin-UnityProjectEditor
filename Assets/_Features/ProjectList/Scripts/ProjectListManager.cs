using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// User flows of the project list scene: open, create, rename, edit, duplicate, delete, export, feedback.
/// Shared data and server access stays in ProjectManager.
/// </summary>
public class ProjectListManager: Singleton<ProjectListManager> {

    public GameObject ProjectExportUIReff;
    public NewProjectUI NewProjectUIPrefab;
    ProjectListUINew _ui;
    NewProjectUI _newProjectUI;

    protected override void Awake() {
        base.Awake();

        _ui = FindAnyObjectByType<ProjectListUINew>();
    }

    public void RefreshProjectList() {
        _ui.RefreshProjectList(() => { });
    }

    public void GetProjectMetadataList(System.Action<List<ProjectMetadata>> onFinished) {
        StartCoroutine(ProjectManager.Instance.DownloadAllProjectsMetadataCoroutine((list) => {
            onFinished(list);
        }));
    }

    #region Context menu actions

    public void OpenProject(ProjectMetadata projectMedata) {
        // Download selected project data
        // Editor then deserializes it once the scene is loaded
        StartCoroutine(OpenProjectCoroutine(projectMedata));
    }

    IEnumerator OpenProjectCoroutine(ProjectMetadata projectMetadata) {
        bool downloadFinished = false;

        UIManager.Instance.ShowUI(UIType.LoadingScreen);
        LoadingScreenUI.SetStatus("Stahuji data projektu…");
        StartCoroutine(ProjectManager.Instance.DownloadProjectData(projectMetadata, (list, success) => {
            downloadFinished = true;
        }));

        while (!downloadFinished)
            yield return null;

        MemoryLogger.Log($"After downloading project data {projectMetadata.projectName}");
        LoadingScreenUI.SetStatus("Otevírám projekt…");
        var loading = SceneLoadingManager.Instance.LoadSceneAsync(SceneType.Editing, 0f);
        while (!loading.IsCompleted)
            yield return null;

        //  UIManager.Instance.HideUI(UIType.LoadingScreen);
        UIManager.Instance.HideUI(UIType.ProjectsList);
        SceneLoadingManager.Instance.UnLoadSceneAsync(SceneType.ProjectList);
    }

    public void CreateNewProject() {
        PopUp.Instance.AskForInput("Název projektu", (userInput) => {
            if (userInput == null) return; // Cancelled (button or ESC)
            if (!CheckProjectName(userInput)) return;

            string newProjectName = UniqueNameEnsure(userInput.Trim());

            // Own model, or a generated one: the editor then lets the user pick the area on the map
            GetNewProjectUI().Ask(newProjectName, source => {
                if (source == null) return; // Back from the first page
                GeneratedModelStyle? style = source == NewProjectSource.GenerateAerial ? GeneratedModelStyle.Aerial
                    : source == NewProjectSource.GenerateColored ? GeneratedModelStyle.Colored : (GeneratedModelStyle?)null;
                CreateProject(newProjectName, style);
            });
        });
    }

    /// <param name="generate">The style of the model to generate, null for an own (uploaded) model</param>
    void CreateProject(string newProjectName, GeneratedModelStyle? generate) {
        string id = System.Guid.NewGuid().ToString();

        ServerCommunicationManager.Instance.CreateProject(newProjectName, id, (success, response) => {
            if (!success) {
                // The names are shared by all accounts, so the name can be taken by someone else's project
                if (response != null && response.Contains("409"))
                    PopUp.Instance.ShowPopUpWindow($"Projekt s názvem „{newProjectName}“ už existuje. Zvolte prosím jiný název.");
                else
                    PopUp.Instance.ShowPopUpWindow("Vytvoření projektu selhalo: " + response);
            } else if (generate != null) {
                ModelGenerationRequest.Set(newProjectName, generate.Value);
            }

            OnProjectCreated(id);
        });
    }

    NewProjectUI GetNewProjectUI() {
        if (_newProjectUI == null) _newProjectUI = Instantiate(NewProjectUIPrefab);
        return _newProjectUI;
    }

    void OnProjectCreated(string id) {
        GetProjectMetadataList((list) => {
            ProjectMetadata createdProject = ProjectManager.Instance.GetProjectMetadataByID(id);
            if (createdProject != null) {
                OpenProject(createdProject);
                return;
            }

            RefreshProjectList();
        });
    }

    public void RenameProject(ProjectMetadata projectMetadata) {
        PopUp.Instance.AskForInput("Přejmenovat projekt", (userInput) => {
            RenameProject(projectMetadata, userInput);
        });
    }

    public void RenameProject(ProjectMetadata projectMetadata, string text) {
        if (text == null) return; // Cancelled (button or ESC)
        if (!CheckProjectName(text)) return;

        ServerCommunicationManager.Instance.EditProjectName(projectMetadata.projectName, text.Trim(), (success, response) => {
            if (!success) {
                PopUp.Instance.ShowPopUpWindow("Failed " + response);
            }

            RefreshProjectList();
        });
    }

    public void EditProject(string oldName, string newName, string description, string imageID, System.Action<bool> onCompleted) {
        oldName = oldName?.Trim();
        newName = newName?.Trim();
        description = description?.Trim();

        // Only a changed name is checked, so an older project whose name has : * ? " < > | can still be edited
        if (newName != oldName && !CheckProjectName(newName)) {
            onCompleted?.Invoke(false);
            return;
        }

        ServerCommunicationManager.Instance.EditProject(oldName, newName, description, imageID, (success, response) => {
            if (!success) {
                PopUp.Instance.ShowPopUpWindow("Failed " + response);
            }

            onCompleted?.Invoke(success);
        });
    }

    public void DuplicateProject(ProjectMetadata projectMetadata) {
        ServerCommunicationManager.Instance.DuplicateProject(projectMetadata.projectName, (success, response) => {
            if (!success) {
                MessageDisplayManager.Instance.ShowMessage("Duplikování projektu selhalo: " + response);
            } else {
                MessageDisplayManager.Instance.ShowMessage("Projekt duplikován!");
            }

            RefreshProjectList();
        });
    }

    public void DeleteProject(ProjectMetadata projectMetadata) {
        ServerCommunicationManager.Instance.DeleteProject(projectMetadata.projectName, (success, response) => {
            if (!success) {
                MessageDisplayManager.Instance.ShowMessage("Projekt se nepodařilo smazat! " + response);
            } else {
                MessageDisplayManager.Instance.ShowMessage("Projekt smazán!");
            }

            RefreshProjectList();
        });
    }

    public void ExportProject(ProjectMetadata projectMetadata) {
        ProjectManager.Instance.GetProjectIframeExport(projectMetadata.projectName, (iframeString) => {
            if (string.IsNullOrEmpty(iframeString))
                return;

            ProjectExportUI exportUI =
                SceneLoadingManager.Instance
                .InstantiateObjectInScene(ProjectExportUIReff)
                .GetComponent<ProjectExportUI>();

            string url = ProjectManager.GetUrlFromIframe(iframeString);

            print($"trying to fill {exportUI.name} with {iframeString} and {url}");

            exportUI.FillTextFields(iframeString, url);
        });
    }

    public void DownloadSurveyResponses(ProjectMetadata projectMetadata) {
        if (projectMetadata == null || string.IsNullOrEmpty(projectMetadata.projectName)) {
            PopUp.Instance.ShowPopUpWindow("Projekt není vybrán.");
            return;
        }

        string projectName = projectMetadata.projectName;
        string exportUrl = $"{ServerCommunicationManager.Instance.serverUrl}/export_survey_csv?project_name={UnityEngine.Networking.UnityWebRequest.EscapeURL(projectName)}";

        ServerCommunicationManager.Instance.StartSurveyResponsesDownload(projectName, (success, data) => {
            if (!success) {
                PopUp.Instance.ShowPopUpWindow("K exportu odpovědí tohoto projektu nemáte oprávnění nebo nastala chyba.");
                return;
            }

            if (string.IsNullOrEmpty(data) || data.Trim() == "[]" || data.Trim() == "{}") {
                PopUp.Instance.ShowPopUpWindow("Pro tento projekt zatím nebyly odeslány žádné odpovědi.");
                return;
            }

            if (WebGLTabOpener.Instance != null) {
                WebGLTabOpener.Instance.OpenLinkInNewTab(exportUrl);
            } else {
                Application.OpenURL(exportUrl);
            }
        });
    }

    public void ShowFeedBack(ProjectMetadata projectMetadata) {
        DownloadSurveyResponses(projectMetadata);
    }

    #endregion

    // A project name is also its folder name on the server. The server refuses '/', '\' and the names '.' and '..';
    // the edit dialog's save also drops : * ? " < > | from the folder name, so the folder wouldn't match the name
    const string ForbiddenNameChars = "/\\:*?\"<>|";

    /// <summary>
    /// Checks a project name before it's sent to the server. Returns null if it's fine, otherwise what to tell the user.
    /// </summary>
    public static string GetProjectNameError(string name) {
        string trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return "Název projektu nesmí být prázdný.";
        if (trimmed == "." || trimmed == "..") return "Název projektu nemůže být jen tečka nebo dvě tečky.";

        string forbidden = new string(trimmed.Where(c => ForbiddenNameChars.IndexOf(c) >= 0).Distinct().ToArray());
        if (forbidden.Length > 0)
            return $"Název projektu nesmí obsahovat {(forbidden.Length == 1 ? "znak" : "znaky")} {string.Join(" ", forbidden.ToCharArray())} " +
                "(nepovolené jsou / \\ : * ? \" < > |).";
        if (trimmed.Any(char.IsControl)) return "Název projektu nesmí obsahovat řídicí znaky.";
        // The server allows 200 bytes, a Czech letter takes two
        if (System.Text.Encoding.UTF8.GetByteCount(trimmed) > 200) return "Název projektu je příliš dlouhý.";
        return null;
    }

    /// <summary>
    /// Shows the name error, if there is one. Returns true when the name can be sent.
    /// </summary>
    static bool CheckProjectName(string name) {
        string error = GetProjectNameError(name);
        if (error == null) return true;
        PopUp.Instance.ShowPopUpWindow(error);
        return false;
    }

    /// <summary>
    /// Appends " (n)" to the name until no existing project uses it.
    /// </summary>
    string UniqueNameEnsure(string name) {
        List<ProjectMetadata> existingProjects = ProjectManager.Instance.GetProjectMetadataList();

        string baseName = name?.Trim() ?? string.Empty;
        string uniqueName = baseName;
        int copyNumber = 1;

        bool NameExists(string checkName) {
            return existingProjects.Any(wr => wr.projectName == checkName);
        }

        if (!NameExists(uniqueName)) {
            return uniqueName;
        }

        while (NameExists(uniqueName)) {
            int lastIndexOfOpenParenthesis = baseName.LastIndexOf('(');
            int lastIndexOfCloseParenthesis = baseName.LastIndexOf(')');
            if (lastIndexOfOpenParenthesis != -1 && lastIndexOfCloseParenthesis == baseName.Length - 1) {
                string suffix = baseName.Substring(lastIndexOfOpenParenthesis + 1, lastIndexOfCloseParenthesis - lastIndexOfOpenParenthesis - 1);
                if (int.TryParse(suffix, out int existingNumber)) {
                    copyNumber = existingNumber + 1;
                    baseName = baseName.Substring(0, lastIndexOfOpenParenthesis).Trim();
                }
            }
            uniqueName = $"{baseName} ({copyNumber})";
            copyNumber++;
        }
        return uniqueName;
    }

}
