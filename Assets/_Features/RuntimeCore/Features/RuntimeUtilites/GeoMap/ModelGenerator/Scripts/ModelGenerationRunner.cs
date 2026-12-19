using System.Collections;
using UnityEngine;

/// <summary>
/// Generating the model of the selected area on the server: sends the job, asks for its progress every few seconds
/// and shows it on the loading screen, then downloads the model and places it by its coordinates.
/// The job runs on the server on its own: leaving the page doesn't stop it, the project picks it up when opened again.
/// </summary>
public class ModelGenerationRunner : MonoBehaviour {

    const float PollSeconds = 2f;       // WebGL can't read a streamed response, so the progress is asked for
    const int MaxPollFailures = 15;     // about half a minute without an answer from the server

    ModelGeneratorUI _ui;
    Coroutine _run;
    string _jobId;
    GeneratedModelStyle _style;
    bool _cancelling, _placing, _showingLoading;

    static string ProjectName => ProjectManager.Instance.SelectedProject.ProjectName;

    void Awake() {
        _ui = GetComponent<ModelGeneratorUI>();
    }

    public void Generate(string nw, string se, GeneratedModelStyle style) {
        Stop();
        _style = style;
        _run = StartCoroutine(GenerateCoroutine(nw, se));
    }

    public void Follow(GeneratorJob job) {
        Stop();
        _style = job.Style;
        _run = StartCoroutine(FollowCoroutine(job));
    }

    /// <summary>Stops showing the generation (it goes on on the server). Not while the finished model is being placed.</summary>
    public void Stop() {
        if (_placing) return;
        if (_run != null) StopCoroutine(_run);
        _run = null;
        HideLoading();
    }

    IEnumerator GenerateCoroutine(string nw, string se) {
        ShowLoading();
        LoadingScreenUI.SetStatus(ModelGeneratorTexts.StatusLine(null));

        GeneratorJob job = null;
        GeneratorError error = null;
        bool answered = false;
        ServerCommunicationManager.Instance.CreateGeneratorJob(ProjectName, nw, se, ProjectName, _style, (j, e) => {
            job = j;
            error = e;
            answered = true;
        });
        yield return new WaitUntil(() => answered);

        if (job == null) {
            Fail(ModelGeneratorTexts.Error(error, _style));
            yield break;
        }
        yield return FollowCoroutine(job);
    }

    IEnumerator FollowCoroutine(GeneratorJob job) {
        ShowLoading();
        _jobId = job.job_id;
        _cancelling = false;
        LoadingScreenUI.SetCancel(Cancel);
        int failures = 0;

        while (!job.IsDone) {
            if (job.state == "failed") {
                Fail(ModelGeneratorTexts.Failure(job));
                yield break;
            }
            if (job.state == "cancelled") {
                HideLoading();
                _ui.ShowSelection();
                yield break;
            }
            if (job.state == "done") { // done without a model, shouldn't happen
                Fail(ModelGeneratorTexts.Failure(job));
                yield break;
            }

            if (!_cancelling) ShowProgress(job);
            yield return new WaitForSecondsRealtime(PollSeconds);

            GeneratorJob next = null;
            GeneratorError error = null;
            bool answered = false;
            ServerCommunicationManager.Instance.GetGeneratorJob(_jobId, (j, e) => {
                next = j;
                error = e;
                answered = true;
            });
            yield return new WaitUntil(() => answered);

            if (next != null) {
                job = next;
                failures = 0;
                continue;
            }
            if (error != null && error.code == "NOT_FOUND") {
                Fail("Generování se na serveru ztratilo. Zkuste to prosím znovu.");
                yield break;
            }
            if (++failures >= MaxPollFailures) {
                Fail(ModelGeneratorTexts.Error(error, _style) + " Model se možná generuje dál, otevřete projekt znovu později.");
                yield break;
            }
            LoadingScreenUI.SetStatus("Spojení se serverem se přerušilo, zkouším to znovu…");
        }

        yield return PlaceCoroutine(job);
    }

    void ShowProgress(GeneratorJob job) {
        string remaining = ModelGeneratorTexts.Remaining(job);
        LoadingScreenUI.SetStatus(ModelGeneratorTexts.StatusLine(job) + (remaining != null ? $" · {remaining}" : ""), job.percent / 100f);
    }

    IEnumerator PlaceCoroutine(GeneratorJob job) {
        _placing = true;
        LoadingScreenUI.SetCancel(null);
        LoadingScreenUI.SetProgress(1f);
        LoadingScreenUI.SetStatus(ModelGeneratorTexts.StatusLine(job));

        ModelAsset asset = null;
        bool downloaded = false;
        AssetManager.Instance.DownloadServerAsset(job.result.asset_hash, ProjectName, "vygenerovaný model", a => {
            asset = a;
            downloaded = true;
        });
        yield return new WaitUntil(() => downloaded);

        if (asset == null) {
            _placing = false;
            Fail("Model se vygeneroval, ale nepodařilo se ho stáhnout. Otevřete prosím projekt znovu.");
            yield break;
        }
        asset.FileName = $"{(string.IsNullOrEmpty(job.name) ? ProjectName : job.name)}.glb";

        yield return CoroutineUtils.TryCoroutine(
            GeoMapLocalizationManager.Instance.PlaceGeneratedModelCoroutine(asset, job.result.origin), Debug.LogException);
        _placing = false;
        _run = null;
        HideLoading();
    }

    void Cancel() {
        if (string.IsNullOrEmpty(_jobId) || _cancelling) return;
        _cancelling = true;
        LoadingScreenUI.SetCancel(null);
        LoadingScreenUI.SetStatus("Ruším generování…");
        ServerCommunicationManager.Instance.CancelGeneratorJob(_jobId, (job, error) => {
            if (job != null || !_showingLoading) return; // the next progress check sees it cancelled
            // Not cancelled (no connection): it can be tried again
            _cancelling = false;
            LoadingScreenUI.SetCancel(Cancel);
        });
    }

    void Fail(string message) {
        HideLoading();
        _run = null;
        _ui.ShowError(message);
    }

    void ShowLoading() {
        if (!_showingLoading) UIManager.Instance.ShowUI(UIType.LoadingScreen);
        _showingLoading = true;
        LoadingScreenUI.SetTitle("Generuji 3D model…", ModelGeneratorTexts.Subtitle(_style, ProjectName));
        LoadingScreenUI.SetProgress(0f);
    }

    void HideLoading() {
        if (!_showingLoading) return;
        _showingLoading = false;
        UIManager.Instance.HideUI(UIType.LoadingScreen);
    }
}
