using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Studio.Logging;

namespace Studio.Tools;

public static class VerifyDesignTool
{
    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(240)
    };
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public static string Execute(string argsJson)
    {
        string? figmaNodeId = null;
        string? componentPath = null;
        int viewportWidth = 1440;
        int viewportHeight = 900;

        if (!string.IsNullOrWhiteSpace(argsJson))
        {
            using var doc = JsonDocument.Parse(argsJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("figmaNodeId", out var n))
                figmaNodeId = n.GetString();
            if (root.TryGetProperty("componentPath", out var p))
                componentPath = p.GetString();
            if (root.TryGetProperty("viewportWidth", out var w))
                viewportWidth = w.GetInt32();
            if (root.TryGetProperty("viewportHeight", out var h))
                viewportHeight = h.GetInt32();
        }

        if (string.IsNullOrWhiteSpace(figmaNodeId))
            return "ERROR: figmaNodeId is required.";

        return RunVerification(figmaNodeId, componentPath, viewportWidth, viewportHeight);
    }

    private static string RunVerification(string figmaNodeId, string? componentPath, int viewportWidth, int viewportHeight)
    {
        var report = new List<string>();
        report.Add("# Design Verification Report");
        report.Add("");

        // Step 1: Get Figma design image
        report.Add("## Step 1: Fetching Figma design image");
        Logger.Info(LogCategory.Tool, $"verify_design: fetching Figma image for node {figmaNodeId}");

        string? figmaDataUrl = null;
        int figmaWidth = 0, figmaHeight = 0;
        bool figmaImageOk = false;

        string? figmaImageJson = Figma.FigmaBridge.SendToolRequest("render_image",
            JsonSerializer.Serialize(new { nodeId = figmaNodeId, format = "png", scale = 1 }), 30);

        if (figmaImageJson is null || figmaImageJson.StartsWith("ERROR") || figmaImageJson.StartsWith("NO_PLUGIN"))
        {
            Logger.Warning(LogCategory.Tool, $"verify_design: Figma image fetch failed", figmaImageJson ?? "null");
            report.Add($"- Figma image unavailable: {figmaImageJson ?? "No response from plugin"}");
            report.Add("  Vision comparison will analyze code structure only (no image).");
        }
        else
        {
            try
            {
                using var imgDoc = JsonDocument.Parse(figmaImageJson);
                var imgRoot = imgDoc.RootElement;
                figmaDataUrl = imgRoot.GetProperty("dataUrl").GetString()!;
                figmaWidth = imgRoot.GetProperty("width").GetInt32();
                figmaHeight = imgRoot.GetProperty("height").GetInt32();
                figmaImageOk = true;
                report.Add($"- Figma design loaded: {figmaWidth}x{figmaHeight}");
                Logger.Info(LogCategory.Tool, $"verify_design: Figma image loaded ({figmaWidth}x{figmaHeight})");
            }
            catch (Exception ex)
            {
                Logger.Error(LogCategory.Tool, $"verify_design: Failed to parse Figma image response", ex.Message);
                report.Add($"- Figma image parse failed: {ex.Message}");
                report.Add("  Vision comparison will analyze code structure only (no image).");
            }
        }

        // Step 2: Build the project
        report.Add("");
        report.Add("## Step 2: Building project");
        string projectDir = ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory;
        bool buildOk = TryBuildProject(projectDir, report);

        // Step 3: Take screenshot of the rendered component
        report.Add("");
        report.Add("## Step 3: Generating preview screenshot");
        string? previewDataUrl = null;
        bool screenshotOk = false;
        string previewPath = string.IsNullOrWhiteSpace(componentPath)
            ? projectDir
            : Path.IsPathRooted(componentPath)
                ? componentPath
                : Path.Combine(projectDir, componentPath);

        if (buildOk)
        {
            previewDataUrl = TryCaptureScreenshot(projectDir, figmaWidth, figmaHeight, report);
            screenshotOk = previewDataUrl is not null;
            if (!screenshotOk)
                Logger.Warning(LogCategory.Tool, "verify_design: screenshot capture returned null");
        }
        else
        {
            report.Add("- Skipping screenshot: build was not successful or not configured");
            Logger.Info(LogCategory.Tool, "verify_design: screenshot skipped (build failed)");
        }

        // Step 4: Compare using vision model
        report.Add("");
        report.Add("## Step 4: Visual comparison");
        string analysis = CallVisionModel(figmaDataUrl, figmaImageOk, previewDataUrl, screenshotOk, report);
        Logger.Info(LogCategory.Tool, $"verify_design: vision model analysis\n{analysis}");

        // Step 5: Final result
        report.Add("");
        report.Add("## Result");
        bool isErr = analysis.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase) ||
                     analysis.StartsWith("SKIPPED", StringComparison.OrdinalIgnoreCase);
        bool hasPass = analysis.Contains("VERDICT: PASS", StringComparison.OrdinalIgnoreCase);
        bool hasFail = analysis.Contains("VERDICT: FAIL", StringComparison.OrdinalIgnoreCase);
        bool passed = !isErr && hasPass && !hasFail;
        if (passed)
        {
            report.Add("VERIFICATION PASSED - The rendered output matches the Figma design.");
            Logger.Info(LogCategory.Tool, "verify_design: overall result PASS");
        }
        else
        {
            string reason = isErr ? "Vision API error" : !hasPass ? "No explicit PASS verdict from vision model" : "Vision model reported FAIL";
            report.Add($"VERIFICATION FAILED - {reason}. See analysis above.");
            Logger.Warning(LogCategory.Tool, $"verify_design: overall result FAIL ({reason})");
        }

        return string.Join("\n", report);
    }

    private static bool TryBuildProject(string projectDir, List<string> report)
    {
        string packageJson = Path.Combine(projectDir, "package.json");
        if (!File.Exists(packageJson))
        {
            report.Add("- No package.json found, skipping build");
            Logger.Info(LogCategory.Tool, "verify_design: no package.json, skipping build");
            return false;
        }

        string? buildScript = null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(packageJson));
            if (doc.RootElement.TryGetProperty("scripts", out var scripts))
            {
                if (scripts.TryGetProperty("build", out var b))
                    buildScript = b.GetString();
            }
        }
        catch { }

        if (string.IsNullOrWhiteSpace(buildScript))
        {
            report.Add("- No 'build' script in package.json, skipping build");
            Logger.Info(LogCategory.Tool, "verify_design: no build script, skipping build");
            return false;
        }

        report.Add("- Running: npm run build");
        Logger.Info(LogCategory.Tool, "verify_design: starting npm run build");
        var psi = new ProcessStartInfo
        {
            FileName = "pwsh",
            Arguments = $"-NoProfile -Command \"npm run build\"",
            WorkingDirectory = projectDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var proc = new Process { StartInfo = psi };
        proc.Start();
        string output = proc.StandardOutput.ReadToEnd();
        string error = proc.StandardError.ReadToEnd();
        proc.WaitForExit(60000);

        if (proc.ExitCode == 0)
        {
            report.Add("- Build succeeded");
            Logger.Info(LogCategory.Tool, "verify_design: build succeeded");
            return true;
        }

        report.Add($"- Build failed (exit code {proc.ExitCode})");
        Logger.Warning(LogCategory.Tool, $"verify_design: build failed (exit {proc.ExitCode})");
        if (output.Length > 0)
            report.Add($"  stdout: {output.Trim()[..Math.Min(output.Length, 500)]}");
        if (error.Length > 0)
            report.Add($"  stderr: {error.Trim()[..Math.Min(error.Length, 500)]}");
        return false;
    }

    private static string? TryCaptureScreenshot(string projectDir, int figmaWidth, int figmaHeight, List<string> report)
    {
        Logger.Info(LogCategory.Tool, "verify_design: starting TryCaptureScreenshot");
        string? previewDir = null;
        bool serverStarted = false;

        using var server = new Process();

        // Use build output in dist/ or create standalone preview
        string distDir = Path.Combine(projectDir, "dist");
        if (Directory.Exists(distDir) && Directory.GetFiles(distDir, "index.html", SearchOption.AllDirectories).Length > 0)
        {
            previewDir = distDir;
            report.Add("- Using build output in dist/");
        }
        else
        {
            previewDir = Path.Combine(Path.GetTempPath(), "studiocli-preview-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(previewDir);
            File.WriteAllText(Path.Combine(previewDir, "index.html"), GeneratePreviewHtml(projectDir));
            report.Add($"- Created standalone preview at {previewDir}");
        }

        // Start Node.js inline HTTP server (no external deps)
        int port = new Random().Next(9100, 9200);
        string safePath = previewDir.Replace("\\", "\\\\").Replace("'", "\\'");
        string nodeScript = $"const h=require('http'),f=require('fs'),p=require('path');const b='{safePath}',m={{'html':'text/html','css':'text/css','js':'text/javascript','json':'application/json','png':'image/png','svg':'image/svg+xml'}};h.createServer((q,r)=>{{const t=q.url=='/'?'index.html':q.url.replace(/^\\//,'');f.readFile(p.join(b,t),(e,d)=>{{if(e){{r.writeHead(404);r.end()}}else{{r.writeHead(200,{{'Content-Type':m[p.extname(t).slice(1)]||'application/octet-stream','Access-Control-Allow-Origin':'*'}});r.end(d)}}}})}}).listen({port});";

        server.StartInfo = new ProcessStartInfo
        {
            FileName = "node",
            Arguments = $"-e \"{nodeScript}\"",
            WorkingDirectory = previewDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        server.Start();
        Thread.Sleep(500);
        string url = $"http://127.0.0.1:{port}";
        serverStarted = true;
        report.Add($"- Started Node.js preview server on port {port}");
        Logger.Info(LogCategory.Tool, $"verify_design: started Node.js preview server on port {port}");

        Logger.Info(LogCategory.Tool, $"verify_design: launching Playwright at {url}");

        // Quick check if Playwright is available before attempting screenshot
        bool playwrightAvailable = false;
        try
        {
            var checkPsi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c npx playwright --version",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using var checkProc = new Process { StartInfo = checkPsi };
            checkProc.Start();
            checkProc.WaitForExit(5000);
            playwrightAvailable = checkProc.ExitCode == 0;
        }
        catch { }

        if (!playwrightAvailable)
        {
            report.Add("- Playwright not available, skipping screenshot");
            Logger.Warning(LogCategory.Tool, "verify_design: Playwright not available, skipping screenshot");
            return null;
        }

        // Take screenshot
        try
        {
            string screenshotPath = Path.Combine(Path.GetTempPath(), $"studiocli-shot-{Guid.NewGuid():N}.png");
            int actualWidth = figmaWidth > 0 ? figmaWidth : 1440;
            int actualHeight = figmaHeight > 0 ? figmaHeight : 900;

            var shotPsi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c npx playwright screenshot --wait-for-timeout 3000 \"{url}\" \"{screenshotPath}\" --viewport-size={actualWidth},{actualHeight}",
                WorkingDirectory = projectDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var shot = new Process { StartInfo = shotPsi };
            shot.Start();
            string shotOut = shot.StandardOutput.ReadToEnd();
            string shotErr = shot.StandardError.ReadToEnd();
            shot.WaitForExit(15000);

            if (shot.ExitCode == 0 && File.Exists(screenshotPath))
            {
                byte[] bytes = File.ReadAllBytes(screenshotPath);
                string base64 = Convert.ToBase64String(bytes);
                File.Delete(screenshotPath);
                report.Add($"- Screenshot captured: {actualWidth}x{actualHeight} ({bytes.Length / 1024} KB)");
                Logger.Info(LogCategory.Tool, $"verify_design: screenshot captured ({bytes.Length / 1024} KB)");
                return $"data:image/png;base64,{base64}";
            }

            string failDetail = !string.IsNullOrWhiteSpace(shotErr) ? shotErr.Trim() : shotOut.Trim();
            Logger.Warning(LogCategory.Tool, $"verify_design: Playwright screenshot failed (exit {shot.ExitCode})", failDetail);
            report.Add($"- Playwright screenshot failed: {failDetail}");
            report.Add("- Install Playwright globally: npm install -g playwright && npx playwright install chromium");
            return null;
        }
        catch (Exception ex)
        {
            Logger.Error(LogCategory.Tool, "verify_design: screenshot exception", ex.Message);
            report.Add($"- Screenshot error: {ex.Message}");
            return null;
        }
        finally
        {
            if (serverStarted && !server.HasExited)
            {
                try
                {
                    server.Kill(entireProcessTree: true);
                    server.WaitForExit(2000);
                }
                catch { }
            }
        }
    }

    private static string GeneratePreviewHtml(string projectDir)
    {
        // Simple preview that embeds the component
        return """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>StudioCLI Preview</title>
<style>
  * { margin: 0; padding: 0; box-sizing: border-box; }
  body { font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif; }
  #root { width: 100%; min-height: 100vh; }
</style>
</head>
<body>
<div id="root">
  <p style="padding: 20px; color: #666;">Preview rendered. If this text is visible, the build output was not found.</p>
</div>
</body>
</html>
""";
    }

    private static string CallVisionModel(string? figmaDataUrl, bool figmaImageOk, string? previewDataUrl, bool screenshotOk, List<string> report)
    {
        string provider = ProjectWorkspace.SelectedVisionProvider ?? "gemini";
        string model = ProjectWorkspace.SelectedVisionModel ?? "gemini-3.5-flash";
        string? customEndpoint = ProjectWorkspace.SelectedVisionEndpoint;

        string endpoint = customEndpoint ?? provider switch
        {
            "openai" => "https://api.openai.com/v1/chat/completions",
            "custom" => "https://api.openai.com/v1/chat/completions",
            _ => "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions"
        };

        string? apiKey = provider switch
        {
            "gemini" => Environment.GetEnvironmentVariable("GEMINI_API_KEY")
                ?? Environment.GetEnvironmentVariable("GOOGLE_API_KEY"),
            "openai" => Environment.GetEnvironmentVariable("OPENAI_API_KEY"),
            _ => Environment.GetEnvironmentVariable("STUDIO_VISION_API_KEY")
        };

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            string keyHint = provider switch
            {
                "gemini" => "Set GEMINI_API_KEY (free @ aistudio.google.com).",
                "openai" => "Set OPENAI_API_KEY.",
                _ => $"Set STUDIO_VISION_API_KEY for your custom endpoint."
            };
            report.Add($"- No API key for vision. {keyHint}");
            report.Add("  Run 'provider vision config' to configure.");
            Logger.Warning(LogCategory.Tool, $"verify_design: vision skipped — no API key for {provider}");
            return "SKIPPED: No API key configured for vision model.";
        }

        report.Add($"- Vision model: {model}");
        Logger.Info(LogCategory.Tool, $"verify_design: calling vision model {model}", $"figmaImage={figmaImageOk} screenshot={screenshotOk}");

        var messages = new List<object>();
        var contentBlocks = new List<object>();

        if (!figmaImageOk && !screenshotOk)
        {
            contentBlocks.Add(new { type = "text", text = "You are a design QA tool. No images were available (Figma plugin could not render, and no screenshot was captured). Review the code structure listed in the report below and provide analysis based on the information provided. State clearly at the start: \"INCONCLUSIVE: No images available for visual comparison.\"" });
        }
        else
        {
            string prompt;
            if (figmaImageOk && screenshotOk)
            {
                prompt = "Compare the Figma design (first image) against the rendered code (second image). Focus on semantic differences: missing elements, wrong colors, broken layout, wrong text. Ignore sub-pixel anti-aliasing, font rendering, or 1-2px rounding differences. If the design looks correct, output VERDICT: PASS. If there are real issues, specify what's wrong and output VERDICT: FAIL.";
            }
            else if (figmaImageOk && !screenshotOk)
            {
                prompt = "You are a design QA tool. Only the FIGMA DESIGN image is available (no screenshot of the rendered code was captured). Analyze the design for any obvious issues or inconsistencies you can spot directly. State clearly at the start: \"PARTIAL: No screenshot available — analyzing Figma design only.\" Your final verdict must be on its own line as either: PASS (design looks consistent) or FAIL (issues found in the design).";
            }
            else
            {
                prompt = "You are a design QA tool. Only the RENDERED CODE screenshot is available (no Figma design image was fetched). Review the rendered output for any obvious visual issues. State clearly at the start: \"PARTIAL: No Figma design available — analyzing rendered output only.\" Your final verdict must be on its own line as either: PASS (no visual issues) or FAIL (issues found).";
            }

            contentBlocks.Add(new { type = "text", text = prompt });

            if (figmaImageOk)
                contentBlocks.Add(new { type = "image_url", image_url = new { url = figmaDataUrl, detail = "high" } });

            if (screenshotOk)
            {
                contentBlocks.Add(new { type = "text", text = "This is the RENDERED CODE screenshot:" });
                contentBlocks.Add(new { type = "image_url", image_url = new { url = previewDataUrl, detail = "high" } });
            }
        }

        messages.Add(new { role = "user", content = contentBlocks.ToArray() });

        var body = new
        {
            model,
            messages,
            max_tokens = 4096,
            temperature = 0
        };

        string json = JsonSerializer.Serialize(body, JsonOptions);

        try
        {
            HttpResponseMessage? response = null;
            string? responseBody = null;
            const int maxVisionRetries = 3;

            for (int attempt = 1; attempt <= maxVisionRetries; attempt++)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                response = Client.Send(request);
                responseBody = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (response.IsSuccessStatusCode)
                    break;

                bool retriable = (int)response.StatusCode == 429 ||
                                 (int)response.StatusCode >= 500;
                if (!retriable || attempt == maxVisionRetries)
                    break;

                int backoffMs = (int)Math.Pow(2, attempt) * 1000 + new Random().Next(0, 500);
                Logger.Warning(LogCategory.Tool, $"verify_design: vision API {(int)response.StatusCode}, retrying in {backoffMs / 1000}s (attempt {attempt}/{maxVisionRetries})");
                report.Add($"- Vision API returned HTTP {(int)response.StatusCode}, retrying in {backoffMs / 1000}s...");
                Thread.Sleep(backoffMs);
            }

            if (response is null || !response.IsSuccessStatusCode)
            {
                string truncated = (responseBody ?? "").Length > 500 ? (responseBody ?? "")[..500] + "..." : responseBody ?? "";
                string statusCode = response is null ? "NO_RESPONSE" : ((int)response.StatusCode).ToString();
                report.Add($"- Vision API error: HTTP {statusCode}");
                report.Add($"  Request body size: {json.Length / 1024} KB");
                Logger.Error(LogCategory.Tool, $"verify_design: vision API returned {statusCode}", $"size={json.Length / 1024}KB body={truncated}");
                return $"ERROR: Vision API returned {statusCode}: {truncated}";
            }

            using var doc = JsonDocument.Parse(responseBody!);
            string analysis = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString() ?? "No analysis returned.";

            bool isErr = analysis.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase) ||
                          analysis.StartsWith("SKIPPED", StringComparison.OrdinalIgnoreCase);
            bool hasPass = analysis.Contains("VERDICT: PASS", StringComparison.OrdinalIgnoreCase);
            bool hasFail = analysis.Contains("VERDICT: FAIL", StringComparison.OrdinalIgnoreCase);
            bool passed = !isErr && hasPass && !hasFail;
            report.Add($"- Vision comparison completed — {(passed ? "PASS" : "FAIL")}");
            report.Add("");
            report.Add("### Visual Analysis");
            report.Add(analysis);
            Logger.Info(LogCategory.Tool, $"verify_design: vision result {(passed ? "PASS" : "FAIL")}");
            return analysis;
        }
        catch (Exception ex)
        {
            report.Add($"- Vision API call failed: {ex.Message}");
            Logger.Error(LogCategory.Tool, "verify_design: vision API exception", ex.Message);
            return $"ERROR: {ex.Message}";
        }
    }
}
