using System;
using UnityEngine;

/// <summary>A model generation on the server (GET /generator/jobs/&lt;id&gt;), see ModelGenerator/README.md on the server.</summary>
[Serializable]
public class GeneratorJob {
    public string job_id;
    public string state; // queued | running | done | failed | cancelled
    public string project_name;
    public string name;
    public string style; // colored | aerial
    public float area_km2;
    public double created; // unix time
    public int queue_position; // 1 = next in line, 0 = not waiting
    public string stage;
    public float percent; // 0-100
    public float eta_s;
    public float elapsed_s;
    public string error;
    public GeneratorResult result;

    public bool IsActive => state == "queued" || state == "running";
    public bool IsDone => state == "done" && result != null && !string.IsNullOrEmpty(result.asset_hash);
    public GeneratedModelStyle Style => GeneratedModelStyles.Parse(style) ?? GeneratedModelStyle.Colored;
}

[Serializable]
public class GeneratorResult {
    public string asset_hash;
    public string[] files;
    public float size_mb;
    public GeneratorOrigin origin;
}

/// <summary>Where the generated model's pivot is: WGS84 and the height above sea level. 1 unit of the model = 1 m.</summary>
[Serializable]
public class GeneratorOrigin {
    public double lat;
    public double lon;
    public float height_m;
}

[Serializable]
public class GeneratorJobList {
    public GeneratorJob[] items;
}

[Serializable]
public class GeneratorError {
    public string code;
    public string message;
    [NonSerialized] public long status;
}

public enum GeneratedModelStyle {
    Colored, // model b: colours from a palette
    Aerial,  // model a: the aerial photo on the surface from the point cloud, roofs from roofer
}

public static class GeneratedModelStyles {

    /// <summary>The server's name of the style (the job's "style").</summary>
    public static string Key(GeneratedModelStyle style) => style == GeneratedModelStyle.Aerial ? "aerial" : "colored";

    public static GeneratedModelStyle? Parse(string key) {
        switch (key) {
            case "colored": return GeneratedModelStyle.Colored;
            case "aerial": return GeneratedModelStyle.Aerial;
            default: return null;
        }
    }
}

/// <summary>
/// "Generate the model" chosen for a new project in the project list: the editor then lets the user pick the area
/// on the map instead of uploading a model. Kept until the editor takes it.
/// </summary>
public static class ModelGenerationRequest {

    static string _projectName;
    static GeneratedModelStyle _style;

    public static void Set(string projectName, GeneratedModelStyle style) {
        _projectName = projectName;
        _style = style;
    }

    public static void Clear() {
        _projectName = null;
    }

    /// <summary>True (once) when the project was just created to generate its model.</summary>
    public static bool Take(string projectName, out GeneratedModelStyle style) {
        style = _style;
        if (_projectName == null || _projectName != projectName) return false;
        _projectName = null;
        return true;
    }
}

/// <summary>Czech texts of the generator's states, stages and errors.</summary>
public static class ModelGeneratorTexts {

    /// <summary>GENERATOR_MAX_AREA_KM2 and GENERATOR_MAX_AREA_KM2_AERIAL of the server.</summary>
    public static float MaxAreaKm2(GeneratedModelStyle style) => style == GeneratedModelStyle.Aerial ? 1f : 2f;

    public static string Subtitle(GeneratedModelStyle style, string projectName) =>
        (style == GeneratedModelStyle.Aerial ? "Model s leteckým snímkem" : "Barevný model")
        + $" pro projekt „{projectName}“. Může to chvíli trvat.";

    public static string StatusLine(GeneratorJob job) {
        if (job == null) return "Odesílám požadavek…";
        switch (job.state) {
            case "queued":
                return job.queue_position > 1 ? $"Čekám ve frontě, před vámi: {job.queue_position - 1}…" : "Čekám, až se uvolní server…";
            case "done":
                return "Hotovo, stahuji model…";
        }
        switch (job.stage) {
            case "start": return "Připravuji generování…";
            case "relief": return "Stahuji výškový model terénu…";
            case "surface": return "Zjišťuji výšky budov a stromů…";
            case "colours": return "Zjišťuji barvy střech a zeleně…";
            case "vectors": return "Stahuji mapová data o území…";
            case "buildings": return "Stavím budovy…";
            case "areas": return "Vytvářím povrchy – silnice, trávu, vodu…";
            case "roofs": return "Modeluji střechy…";
            case "meshes": return "Skládám 3D model…";
            case "materials": return "Nastavuji barvy materiálů…";
            case "names": return "Přidávám názvy ulic…";
            // aerial (model a)
            case "shared": return "Rozpoznávám budovy z mračna bodů…";
            case "main": return "Připravuji model s leteckým snímkem…";
            case "sheets": return "Hledám mapové listy mračna bodů…";
            case "cloud": return "Stahuji mračno bodů povrchu…";
            case "footprints": return "Stahuji půdorysy budov a silnice…";
            case "roofer": return "Modeluji střechy…";
            case "terrain": return "Vytvářím terén…";
            case "heightmesh": return "Skládám výškovou síť…";
            case "texture": return "Potahuji model leteckým snímkem…";
            case "assemble": return "Skládám 3D model…";
            default: return "Generuji model…";
        }
    }

    public static string Remaining(GeneratorJob job) {
        if (job == null || job.state != "running" || job.eta_s <= 0f) return null;
        int minutes = Mathf.CeilToInt(job.eta_s / 60f);
        return minutes <= 1 ? "zbývá méně než minuta" : $"zbývá asi {minutes} min";
    }

    public static string Error(GeneratorError error, GeneratedModelStyle style) {
        if (error == null) return "Generování se nezdařilo.";
        switch (error.code) {
            case "ALREADY_RUNNING": return "Už se vám generuje jiný model. Počkejte, až doběhne.";
            case "DAILY_LIMIT": return "Dnes jste už vygenerovali nejvíc modelů, kolik lze. Zkuste to zítra.";
            case "QUEUE_FULL": return "Server má teď moc práce. Zkuste to prosím za chvíli.";
            case "AREA_TOO_LARGE": return $"Vybrané území je moc velké, nejvýš {MaxAreaKm2(style):0.#} km².";
            case "BAD_COORDINATES": return "Vybrané území je mimo Českou republiku nebo je neplatné.";
            case "GENERATOR_UNAVAILABLE": return "Generátor modelů teď neběží. Zkuste to prosím později.";
            case "NO_CONNECTION": return "Nepodařilo se spojit se serverem.";
            default: return "Generování se nezdařilo" + (string.IsNullOrEmpty(error.message) ? "." : $": {error.message}");
        }
    }

    public static string Failure(GeneratorJob job) {
        if (job == null || string.IsNullOrEmpty(job.error)) return "Generování se nezdařilo.";
        string e = job.error.ToLowerInvariant();
        if (e.Contains("memory")) return "Serveru došla paměť. Zkuste prosím menší území.";
        if (e.Contains("restart")) return "Server se během generování restartoval. Zkuste to prosím znovu.";
        if (e.Contains("coordinates")) return "Vybrané území je mimo Českou republiku nebo je neplatné.";
        if (e.Contains("took longer")) return "Generování trvalo moc dlouho. Zkuste prosím menší území.";
        return "Generování se nezdařilo: " + job.error;
    }
}
