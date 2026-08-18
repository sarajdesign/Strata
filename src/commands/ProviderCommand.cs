using Spectre.Console;
using System.Text.Json;
using Studio.Providers;

namespace Studio.Commands;

public sealed class ProviderCommand : ICommand
{
    private sealed record ModelInfo(string Id, bool IsFree);

    public string Name => "provider";

    public bool Execute(string[] args)
    {
        if (args.Length == 0)
        {
            PrintStatus();
            return true;
        }

        switch (args[0].ToLowerInvariant())
        {
            case "list":
                return ListProviders();

            case "config":
                return ConfigProvider(args.Skip(1).ToArray());

            case "reset":
                return ResetProvider();

            case "check":
                return CheckProvider();

            case "models":
                return ListModels();

            case "prompt-tier":
                return SetPromptTier(args.Skip(1).ToArray());

            case "vision":
                return ConfigureVision(args.Skip(1).ToArray());

            default:
                Console.WriteLine($"Unknown provider subcommand '{args[0]}'.");
                Console.WriteLine("Usage: provider [list|config|reset|check|models|prompt-tier|vision]");
                return true;
        }
    }

    private void PrintStatus()
    {
        Console.WriteLine("Provider System");
        Console.WriteLine("--------------");

        var selected = ProviderRegistry.GetSelected();
        if (selected is not null)
        {
            string name = FormatProviderName(selected);
            string keyStatus = selected.IsConfigured ? "configured" : "no API key set";
            string model = ProjectWorkspace.SelectedProviderModel ?? selected.DefaultModel ?? "custom";
            Console.WriteLine($"Active : {name} ({keyStatus})");
            Console.WriteLine($"Model  : {model}");
            Console.WriteLine($"Tier   : {ProjectWorkspace.SelectedPromptTier ?? "full"}");
        }
        else
        {
            Console.WriteLine("Active : none");
        }

        Console.WriteLine();
        Console.WriteLine("Run \"provider list\" to see all providers.");
        Console.WriteLine("Run \"provider config\" to configure.");
        Console.WriteLine("Set STUDIO_<NAME>_KEY environment variable for API key.");
    }

    private bool ListProviders()
    {
        Console.WriteLine("Available Providers");
        Console.WriteLine("-------------------");

        var selected = ProviderRegistry.GetSelected();
        var all = ProviderRegistry.GetAll();

        // Calculate column widths
        int nameWidth = all.Max(p => FormatProviderName(p).Length);
        nameWidth = Math.Max(nameWidth, "Provider".Length);

        int modelWidth = all.Max(p => GetDisplayModel(p).Length);
        modelWidth = Math.Max(modelWidth, "Model".Length);

        int keyWidth = all.Max(p => p.IsConfigured ? "key set".Length : "no key".Length);
        keyWidth = Math.Max(keyWidth, "Key".Length);
        int tierWidth = 7; // "compact" or "full"

        // Header
        string fmt = $" {{0}} {{1}} {{2,-{nameWidth}}}  {{3,-{modelWidth}}}  {{4,-{keyWidth}}}  {{5,-{tierWidth}}}";
        Console.WriteLine(string.Format(fmt, "", "", "Provider", "Model", "Key", "Tier"));
        Console.WriteLine(string.Format(fmt, "", "", new string('-', nameWidth), new string('-', modelWidth), new string('-', keyWidth), new string('-', tierWidth)));

        string globalTier = ProjectWorkspace.SelectedPromptTier ?? "full";

        for (int i = 0; i < all.Count; i++)
        {
            var provider = all[i];
            string marker = provider.Name.Equals(selected?.Name, StringComparison.OrdinalIgnoreCase) ? "*" : " ";
            string name = FormatProviderName(provider);
            string pm = GetDisplayModel(provider);
            string keyStatus = provider.IsConfigured ? "key set" : "no key";
            string tier = provider.Name.Equals(selected?.Name, StringComparison.OrdinalIgnoreCase) ? globalTier : "-";
            Console.WriteLine(string.Format(fmt, marker, i, name, pm, keyStatus, tier));
        }

        Console.WriteLine();
        Console.WriteLine("* = active provider");
        return true;
    }

    private static string FormatProviderName(IProvider provider)
    {
        if (provider.Name.Equals("custom", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(ProjectWorkspace.SelectedCustomProviderName))
        {
            string cn = ProjectWorkspace.SelectedCustomProviderName;
            return cn.Equals(provider.DisplayName, StringComparison.OrdinalIgnoreCase)
                ? provider.DisplayName
                : $"{provider.DisplayName} ({cn})";
        }
        return provider.DisplayName;
    }

    private static string GetDisplayModel(IProvider provider)
    {
        if (provider.Name.Equals(ProviderRegistry.SelectedProviderName, StringComparison.OrdinalIgnoreCase)
            && ProjectWorkspace.SelectedProviderModel is not null)
            return ProjectWorkspace.SelectedProviderModel;
        return provider.DefaultModel ?? "custom";
    }

    private bool ConfigProvider(string[] args)
    {
        var all = ProviderRegistry.GetAll();
        var selected = ProviderRegistry.GetSelected();

        Console.WriteLine("Provider Configuration");
        Console.WriteLine("---------------------");
        Console.WriteLine("Press Esc to abort.");
        Console.WriteLine();

        // Step 1: Select provider
            Console.WriteLine("Step 1: Select Provider");
            Console.WriteLine("Enter a number, type to search, or press Enter for default.");
            var providerNames = all.Select(p => p.DisplayName).ToList();
            string? picked = ConsoleInput.SelectFromList(providerNames, selected?.DisplayName, "Provider > ");
            if (picked is null) return true;

            var provider = all.First(p => p.DisplayName.Equals(picked, StringComparison.OrdinalIgnoreCase));
            ProviderRegistry.Select(provider.Name);
        Console.WriteLine($"Selected {provider.DisplayName}.");
        Console.WriteLine();

        bool isCustom = provider.Name.Equals("custom", StringComparison.OrdinalIgnoreCase);
        int step = 2;

        // Step 2 (custom only): Provider Name
        string? customName = null;
        if (isCustom)
        {
            Console.WriteLine($"Step {step++}: Provider Name");
            Console.Write("Name > ");
            string? nameInput = ConsoleInput.ReadLineOrAbort();
            if (nameInput is null) return true;
            customName = nameInput.Trim();
            if (customName.Length > 0)
            {
                ProjectWorkspace.SelectedCustomProviderName = customName;
                Console.WriteLine($"Provider name set to {customName}.");
            }
            else
            {
                customName = null;
            }
            Console.WriteLine();
        }

        // Step: API Endpoint (custom providers only)
        if (isCustom)
        {
            Console.WriteLine($"Step {step++}: API Endpoint");
            string defaultEndpoint = ProjectWorkspace.SelectedProviderEndpoint ?? provider.DefaultEndpoint;
            if (string.IsNullOrWhiteSpace(defaultEndpoint))
                Console.Write("Endpoint > ");
            else
                Console.Write($"Endpoint ({defaultEndpoint}) > ");

            string? endpointInput = ConsoleInput.ReadLineOrAbort();
            if (endpointInput is null) return true;

            string endpointTrimmed = endpointInput.Trim();
            if (endpointTrimmed.Length > 0)
            {
                ProjectWorkspace.SelectedProviderEndpoint = endpointTrimmed;
                Console.WriteLine($"Endpoint set to {endpointTrimmed}.");
            }
            else if (ProjectWorkspace.SelectedProviderEndpoint is not null)
            {
                Console.WriteLine($"Using {ProjectWorkspace.SelectedProviderEndpoint}.");
            }
            else
            {
                Console.WriteLine($"Using default endpoint ({provider.DefaultEndpoint}).");
            }
            Console.WriteLine();
        }

        // Step: Model List Endpoint (custom only, optional)
        if (isCustom)
        {
            Console.WriteLine($"Step {step++}: Model List Endpoint (optional)");
            string? currentMle = ProjectWorkspace.SelectedModelListEndpoint;
            string promptMle = currentMle ?? "(auto)";
            Console.WriteLine("Leave empty to auto-detect from chat endpoint.");
            Console.Write($"Models Endpoint ({promptMle}) > ");
            string? mleInput = ConsoleInput.ReadLineOrAbort();
            if (mleInput is null) return true;
            string mleTrimmed = mleInput.Trim();
            if (mleTrimmed.Length > 0)
            {
                ProjectWorkspace.SelectedModelListEndpoint = mleTrimmed;
                Console.WriteLine($"Models endpoint set to {mleTrimmed}.");
            }
            else if (currentMle is not null)
            {
                Console.WriteLine($"Using {currentMle}.");
            }
            else
            {
                ProjectWorkspace.SelectedModelListEndpoint = null;
                Console.WriteLine("Using auto-detection.");
            }
            Console.WriteLine();
        }

        // Step: API Key
        Console.WriteLine($"Step {step++}: API Key");
        string varName = $"STUDIO_{provider.Name.ToUpperInvariant()}_KEY";
        bool configured = provider.IsConfigured;
        Console.WriteLine(configured ? "API key is currently set." : "API key is not set.");
        Console.Write("API Key (leave empty to keep current) > ");

        string? keyInput = ConsoleInput.ReadLineOrAbort();
        if (keyInput is null) return true;

        string keyTrimmed = keyInput.Trim();
        if (keyTrimmed.Length > 0)
        {
            DotEnv.Set(varName, keyTrimmed);
            Console.WriteLine("API key saved.");
        }
        else
        {
            Console.WriteLine(configured ? "API key unchanged." : "No API key set.");
        }
        Console.WriteLine();

        // Fetch models using current endpoint and key
        string fetchEndpoint = ProjectWorkspace.SelectedProviderEndpoint ?? provider.DefaultEndpoint;
        string? fetchKey = Environment.GetEnvironmentVariable(varName);
        var allModels = TryFetchModels(fetchEndpoint, fetchKey);

        // Step: Select Model
        string? currentModel = ProjectWorkspace.SelectedProviderModel ?? provider.DefaultModel;

        if (allModels is { Count: > 0 })
        {
            Console.WriteLine($"Step {step++}: Select Model");
            Console.WriteLine("Enter a number, type to search, or press Enter for default.");

            var modelDisplay = allModels.Select(FormatModelDisplay).ToList();
            string? selectedDisplay = ConsoleInput.SelectFromList(modelDisplay, currentModel, "Model > ");
            if (selectedDisplay is null) return true;

            string selectedModel = StripFreeTag(selectedDisplay);
            Console.WriteLine($"Model set to {selectedModel}.");
            Console.WriteLine();

            // Step: Select Variant
            var variants = allModels
                .Where(m => m.Id.StartsWith(selectedModel + "-", StringComparison.OrdinalIgnoreCase)
                    && !m.Id.Equals(selectedModel, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (variants.Count > 0)
            {
                Console.WriteLine($"Step {step++}: Select Variant");
                Console.WriteLine("Enter a number, type to search, or press Enter to skip.");
                var variantDisplay = variants.Select(FormatModelDisplay).ToList();
                string? variantPick = ConsoleInput.SelectFromList(variantDisplay, prompt: "Variant > ", allowSkip: true);
                if (variantPick is null) return true;
                if (variantPick != "\0")
                {
                    selectedModel = StripFreeTag(variantPick);
                    Console.WriteLine($"Variant set to {selectedModel}.");
                }
                else
                {
                    Console.WriteLine("No variant selected.");
                }
                Console.WriteLine();
            }

            ProjectWorkspace.SelectedProviderModel = selectedModel;
        }
        else
        {
            Console.WriteLine($"Step {step++}: Select Model");
            Console.WriteLine("No models fetched from API. Enter model name manually.");
            Console.Write($"Model ({currentModel ?? "none"}) > ");
            string? manualModel = ConsoleInput.ReadLineOrAbort();
            if (manualModel is null) return true;
            string modelTrimmed = manualModel.Trim();
            if (modelTrimmed.Length > 0)
            {
                ProjectWorkspace.SelectedProviderModel = modelTrimmed;
                Console.WriteLine($"Model set to {modelTrimmed}.");
            }
            else
            {
                Console.WriteLine($"Model {currentModel ?? "(none)"} preserved.");
            }
            Console.WriteLine();
        }

        // Step: Model Alias
        Console.WriteLine($"Step {step++}: Model Alias (optional)");
        string currentAlias = ProjectWorkspace.SelectedModelAlias ?? "(none)";
        Console.Write($"Alias ({currentAlias}) > ");
        string? aliasInput = ConsoleInput.ReadLineOrAbort();
        if (aliasInput is null) return true;
        string aliasTrimmed = aliasInput.Trim();
        if (aliasTrimmed.Length > 0)
        {
            ProjectWorkspace.SelectedModelAlias = aliasTrimmed;
            Console.WriteLine($"Alias set to {aliasTrimmed}.");
        }
        else
        {
            Console.WriteLine("No alias set.");
        }
        Console.WriteLine();

        // Step: Temperature
        Console.WriteLine($"Step {step++}: Temperature (optional)");
        string currentTemp = ProjectWorkspace.SelectedTemperature.HasValue
            ? ProjectWorkspace.SelectedTemperature.Value.ToString("F2") : "(default)";
        Console.Write($"Temperature 0.0-2.0 ({currentTemp}) > ");
        string? tempInput = ConsoleInput.ReadLineOrAbort();
        if (tempInput is null) return true;
        string tempTrimmed = tempInput.Trim();
        if (tempTrimmed.Length > 0 && double.TryParse(tempTrimmed, out double tempVal) && tempVal >= 0 && tempVal <= 2)
        {
            ProjectWorkspace.SelectedTemperature = tempVal;
            Console.WriteLine($"Temperature set to {tempVal:F2}.");
        }
        else if (tempTrimmed.Length > 0)
        {
            Console.WriteLine("Invalid temperature. Using default.");
            ProjectWorkspace.SelectedTemperature = null;
        }
        else
        {
            Console.WriteLine("Using default temperature.");
        }
        Console.WriteLine();

        // Step: Context Limit
        Console.WriteLine($"Step {step++}: Context Limit (optional, in tokens)");
        string currentLimit = ProjectWorkspace.SelectedContextLimit.HasValue
            ? ProjectWorkspace.SelectedContextLimit.Value.ToString("N0") : "(auto)";
        Console.Write($"Context Limit ({currentLimit}) > ");
        string? limitInput = ConsoleInput.ReadLineOrAbort();
        if (limitInput is null) return true;
        string limitTrimmed = limitInput.Trim();
        if (limitTrimmed.Length > 0 && int.TryParse(limitTrimmed, out int limitVal) && limitVal > 0)
        {
            ProjectWorkspace.SelectedContextLimit = limitVal;
            Console.WriteLine($"Context limit set to {limitVal:N0}.");
        }
        else if (limitTrimmed.Length > 0)
        {
            Console.WriteLine("Invalid context limit. Using auto.");
            ProjectWorkspace.SelectedContextLimit = null;
        }
        else
        {
            Console.WriteLine("Using automatic context limit.");
        }
        Console.WriteLine();

        // Step: Prompt Tier
        Console.WriteLine($"Step {step++}: Prompt Tier");
        string currentTier = ProjectWorkspace.SelectedPromptTier ?? "full";
        Console.Write($"Tier (lean|compact|full) ({currentTier}) > ");
        string? tierInput = ConsoleInput.ReadLineOrAbort();
        if (tierInput is null) return true;
        string tierTrimmed = tierInput.Trim().ToLowerInvariant();
        if (tierTrimmed is "lean" or "compact" or "full")
        {
            ProjectWorkspace.SelectedPromptTier = tierTrimmed;
            Console.WriteLine($"Prompt tier set to '{tierTrimmed}'.");
        }
        else if (tierTrimmed.Length > 0)
        {
            Console.WriteLine($"Invalid tier '{tierInput.Trim()}'. Kept '{currentTier}'.");
        }
        else
        {
            Console.WriteLine($"Using '{currentTier}'.");
        }
        Console.WriteLine();

        ProjectWorkspace.SaveWorkspace();
        Console.WriteLine("Configuration saved.\n");

        // Verification
        Console.Write("Verifying endpoint... ");
        string verifyEndpoint = ProjectWorkspace.SelectedProviderEndpoint ?? provider.DefaultEndpoint;
        string? verifyKey = Environment.GetEnvironmentVariable(varName);
        var verifyModels = TryFetchModels(verifyEndpoint, verifyKey);
        if (verifyModels is { Count: > 0 })
        {
            Console.WriteLine($"OK ({verifyModels.Count} models available)");
        }
        else
        {
            Console.WriteLine("unreachable (check endpoint and API key)");
        }

        return true;
    }

    private bool ResetProvider()
    {
        var all = ProviderRegistry.GetAll();
        var selected = ProviderRegistry.GetSelected();

        Console.WriteLine("Reset Provider");
        Console.WriteLine("--------------");
        Console.WriteLine("Enter a number, type to search, or press Enter for default.");
        Console.WriteLine();

        var providerNames = all.Select(p => p.DisplayName).ToList();
        string? picked = ConsoleInput.SelectFromList(providerNames, selected?.DisplayName, "Provider > ");
        if (picked is null) return true;

        var provider = all.First(p => p.DisplayName.Equals(picked, StringComparison.OrdinalIgnoreCase));
        string name = provider.Name;
        string varName = $"STUDIO_{name.ToUpperInvariant()}_KEY";
        string altVarName = $"{name.ToUpperInvariant()}_API_KEY";

        DotEnv.Unset(varName);
        DotEnv.Unset(altVarName);

        bool isCustomOrOpenRouter = name.Equals("custom", StringComparison.OrdinalIgnoreCase)
            || name.Equals("openrouter", StringComparison.OrdinalIgnoreCase);

        if (isCustomOrOpenRouter)
        {
            ProjectWorkspace.SelectedProviderModel = "none";
        }
        else
        {
            ProjectWorkspace.SelectedProviderModel = provider.DefaultModel;
        }

        if (name.Equals("custom", StringComparison.OrdinalIgnoreCase))
        {
            ProjectWorkspace.SelectedCustomProviderName = null;
        }

        if (ProviderRegistry.SelectedProviderName?.Equals(name, StringComparison.OrdinalIgnoreCase) == true)
        {
            ProjectWorkspace.SelectedProviderEndpoint = null;
        }

        ProjectWorkspace.SelectedModelAlias = null;
        ProjectWorkspace.SelectedTemperature = null;
        ProjectWorkspace.SelectedContextLimit = null;

        ProjectWorkspace.SaveWorkspace();
        Console.WriteLine($"{provider.DisplayName} has been reset.");
        return true;
    }

    private bool CheckProvider()
    {
        var selected = ProviderRegistry.GetSelected();
        if (selected is null)
        {
            Console.WriteLine("No provider selected.");
            return true;
        }

        string endpoint = ProjectWorkspace.SelectedProviderEndpoint ?? selected.DefaultEndpoint;
        string varName = $"STUDIO_{selected.Name.ToUpperInvariant()}_KEY";
        string? apiKey = Environment.GetEnvironmentVariable(varName);

        Console.WriteLine($"Provider : {selected.DisplayName}");
        Console.WriteLine($"Endpoint : {endpoint}");
        Console.WriteLine($"API Key  : {(apiKey is not null ? "set" : "not set")}");

        Console.Write("Verifying endpoint... ");
        var models = TryFetchModels(endpoint, apiKey);
        if (models is { Count: > 0 })
        {
            Console.WriteLine($"OK ({models.Count} models available)");
        }
        else
        {
            Console.WriteLine("unreachable (check endpoint and API key)");
        }

        return true;
    }

    private bool ListModels()
    {
        var provider = ProviderRegistry.GetSelected();
        if (provider is null)
        {
            Console.WriteLine("No provider selected.");
            return true;
        }

        string endpoint = ProjectWorkspace.SelectedProviderEndpoint ?? provider.DefaultEndpoint;
        string? apiKey = Environment.GetEnvironmentVariable($"STUDIO_{provider.Name.ToUpperInvariant()}_KEY");
        var models = TryFetchModels(endpoint, apiKey);

        if (models is null || models.Count == 0)
        {
            Console.WriteLine("No models found.");
            return true;
        }

        var table = new Table();
        table.AddColumns("Model", "Pricing");

        foreach (var m in models.OrderBy(m => m.Id))
        {
            string pricing = m.IsFree ? "[green]FREE[/]" : "[yellow]Paid[/]";
            table.AddRow(m.Id, pricing);
        }

        AnsiConsole.Write(table);
        return true;
    }

    private static List<ModelInfo>? TryFetchModels(string? endpoint, string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return null;

        var candidates = new List<string>();

        string? customMle = ProjectWorkspace.SelectedModelListEndpoint;
        if (!string.IsNullOrWhiteSpace(customMle))
            candidates.Add(customMle.TrimEnd('/'));

        string trimmed = endpoint.TrimEnd('/');

        if (trimmed.EndsWith("/chat/completions"))
            candidates.Add(trimmed[..^"/chat/completions".Length] + "/models");
        else if (trimmed.EndsWith("/v1/chat/completions"))
            candidates.Add(trimmed[..^"/v1/chat/completions".Length] + "/v1/models");
        else if (trimmed.EndsWith("/models"))
            candidates.Add(trimmed);

        candidates.Add(trimmed + "/models");

        try
        {
            var uri = new Uri(endpoint);
            string baseUrl = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');

            int lastSlash = baseUrl.LastIndexOf('/');
            if (lastSlash > 8)
            {
                string parent = baseUrl[..lastSlash];
                candidates.Add(parent + "/models");
                if (parent.EndsWith("/v1"))
                    candidates.Add(parent[..^3] + "/models");
            }

            string origin = $"{uri.Scheme}://{uri.Authority}";
            candidates.Add(origin + "/v1/models");
            candidates.Add(origin + "/api/tags");
        }
        catch { }

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.TryParseAdd("opencode/0.1.0");
        if (!string.IsNullOrWhiteSpace(apiKey))
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

        var errors = new List<string>();

        foreach (string url in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                string json = client.GetStringAsync(url).GetAwaiter().GetResult();
                using var doc = JsonDocument.Parse(json);

                var models = new List<ModelInfo>();

                if (doc.RootElement.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in data.EnumerateArray())
                    {
                        if (!item.TryGetProperty("id", out JsonElement id)) continue;

                        bool isFree = false;
                        if (item.TryGetProperty("pricing", out JsonElement pricing))
                        {
                            string prompt = pricing.TryGetProperty("prompt", out JsonElement p) ? p.GetString()! : "0";
                            string completion = pricing.TryGetProperty("completion", out JsonElement c) ? c.GetString()! : "0";
                            string request = pricing.TryGetProperty("request", out JsonElement r) ? r.GetString()! : "0";
                            double discount = pricing.TryGetProperty("discount", out JsonElement d) ? d.GetDouble() : 0;
                            isFree = discount == 1.0 || (prompt == "0" && completion == "0" && request == "0");
                        }

                        models.Add(new ModelInfo(id.GetString()!, isFree));
                    }
                }
                else if (doc.RootElement.TryGetProperty("models", out JsonElement ollamaModels) && ollamaModels.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in ollamaModels.EnumerateArray())
                    {
                        if (item.TryGetProperty("name", out JsonElement name))
                            models.Add(new ModelInfo(name.GetString()!, true));
                        else if (item.TryGetProperty("model", out JsonElement model))
                            models.Add(new ModelInfo(model.GetString()!, true));
                    }
                }

                if (models.Count > 0)
                    return models;
            }
            catch (Exception ex)
            {
                errors.Add($"[{url}] {ex.GetType().Name}: {ex.Message}");
            }
        }

        Console.Error.WriteLine("Model fetch failed. Tried:");
        foreach (string err in errors)
            Console.Error.WriteLine($"  {err}");

        return null;
    }

    private static bool SetPromptTier(string[] args)
    {
        string current = ProjectWorkspace.SelectedPromptTier ?? "full";

        if (args.Length == 0)
        {
            Console.WriteLine($"Current prompt tier: {current}");
            Console.WriteLine("Usage: provider prompt-tier [lean|compact|full]");
            return true;
        }

        string tier = args[0].ToLowerInvariant();
        if (tier is not "lean" and not "compact" and not "full")
        {
            Console.WriteLine($"Invalid tier '{args[0]}'. Use 'lean', 'compact', or 'full'.");
            return true;
        }

        ProjectWorkspace.SelectedPromptTier = tier;
        ProjectWorkspace.SaveWorkspace();
        Console.WriteLine($"Prompt tier set to '{tier}'.");
        return true;
    }

    private static bool ConfigureVision(string[] args)
    {
        if (args.Length == 0 || args[0].ToLowerInvariant() == "status")
        {
            PrintVisionStatus();
            return true;
        }

        if (args[0].ToLowerInvariant() == "reset")
        {
            return ResetVision();
        }

        bool isConfig = args[0].ToLowerInvariant() == "config";

        if (!isConfig && args[0].ToLowerInvariant() != "config")
        {
            Console.WriteLine("Usage: provider vision [status|config|reset]");
            return true;
        }

        Console.WriteLine("Vision Provider Configuration");
        Console.WriteLine("----------------------------");
        Console.WriteLine("Press Esc to abort.");
        Console.WriteLine();

        // Step 1: Select vision provider
        Console.WriteLine("Step 1: Select Vision Provider");
        Console.WriteLine("Enter a number, type to search, or press Enter for default.");
        var visionProviders = new List<string> { "Gemini", "OpenAI", "Custom" };
        string? currentVp = ProjectWorkspace.SelectedVisionProvider;
        string currentDisplay = currentVp switch
        {
            "gemini" => "Gemini",
            "openai" => "OpenAI",
            _ => currentVp ?? "Gemini"
        };
        string? picked = ConsoleInput.SelectFromList(visionProviders, currentDisplay, "Provider > ");
        if (picked is null) return true;

        string selectedProvider = picked.ToLowerInvariant() switch
        {
            "gemini" => "gemini",
            "openai" => "openai",
            _ => "custom"
        };
        ProjectWorkspace.SelectedVisionProvider = selectedProvider;
        Console.WriteLine($"Selected {picked}.");
        Console.WriteLine();

        // Step 2: Model
        Console.WriteLine("Step 2: Vision Model");
        string defaultModel = selectedProvider switch
        {
            "gemini" => "gemini-3.5-flash",
            "openai" => "gpt-4o-mini",
            _ => ""
        };
        string currentModel = ProjectWorkspace.SelectedVisionModel ?? defaultModel;
        Console.Write($"Model ({currentModel}) > ");
        string? modelInput = ConsoleInput.ReadLineOrAbort();
        if (modelInput is null) return true;
        string modelTrimmed = modelInput.Trim();
        if (modelTrimmed.Length > 0)
        {
            ProjectWorkspace.SelectedVisionModel = modelTrimmed;
            Console.WriteLine($"Model set to {modelTrimmed}.");
        }
        else
        {
            ProjectWorkspace.SelectedVisionModel = currentModel;
            Console.WriteLine($"Using {currentModel}.");
        }
        Console.WriteLine();

        // Step 3: Endpoint (custom only)
        if (selectedProvider == "custom")
        {
            Console.WriteLine("Step 3: API Endpoint");
            string currentEndpoint = ProjectWorkspace.SelectedVisionEndpoint ?? "https://api.openai.com/v1/chat/completions";
            Console.Write($"Endpoint ({currentEndpoint}) > ");
            string? endpointInput = ConsoleInput.ReadLineOrAbort();
            if (endpointInput is null) return true;
            string endpointTrimmed = endpointInput.Trim();
            if (endpointTrimmed.Length > 0)
            {
                ProjectWorkspace.SelectedVisionEndpoint = endpointTrimmed;
                Console.WriteLine($"Endpoint set to {endpointTrimmed}.");
            }
            else
            {
                Console.WriteLine($"Using {currentEndpoint}.");
            }
            Console.WriteLine();
        }
        else
        {
            ProjectWorkspace.SelectedVisionEndpoint = null;
        }

        // Step final: API Key
        Console.WriteLine($"Step {(selectedProvider == "custom" ? 4 : 3)}: API Key");
        string envVar = selectedProvider switch
        {
            "gemini" => "GEMINI_API_KEY",
            "openai" => "OPENAI_API_KEY",
            _ => "STUDIO_VISION_API_KEY"
        };
        bool hasKey = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(envVar));
        Console.WriteLine(hasKey ? "API key is currently set." : "API key is not set.");
        Console.Write($"API Key (leave empty to keep current) [{envVar}] > ");
        string? keyInput = ConsoleInput.ReadLineOrAbort();
        if (keyInput is null) return true;
        string keyTrimmed = keyInput.Trim();
        if (keyTrimmed.Length > 0)
        {
            DotEnv.Set(envVar, keyTrimmed);
            Console.WriteLine("API key saved.");
        }
        else
        {
            Console.WriteLine(hasKey ? "API key unchanged." : "No API key set.");
        }
        Console.WriteLine();

        ProjectWorkspace.SaveWorkspace();
        Console.WriteLine("Vision configuration saved.\n");

        // Verification
        Console.Write("Checking API key... ");
        string? verifyKey = Environment.GetEnvironmentVariable(envVar);
        Console.WriteLine(!string.IsNullOrWhiteSpace(verifyKey) ? "OK" : "not set (vision will not work)");

        return true;
    }

    private static void PrintVisionStatus()
    {
        Console.WriteLine("Vision Provider");
        Console.WriteLine("---------------");

        string? provider = ProjectWorkspace.SelectedVisionProvider;
        if (string.IsNullOrWhiteSpace(provider))
        {
            Console.WriteLine("Not configured (uses Gemini / GEMINI_API_KEY by default)");
            return;
        }

        string displayName = provider switch
        {
            "gemini" => "Gemini",
            "openai" => "OpenAI",
            _ => ProjectWorkspace.SelectedVisionProvider ?? "custom"
        };
        string model = ProjectWorkspace.SelectedVisionModel ?? "default";
        string endpoint = ProjectWorkspace.SelectedVisionEndpoint ?? "(auto)";
        string envVar = provider switch
        {
            "gemini" => "GEMINI_API_KEY",
            "openai" => "OPENAI_API_KEY",
            _ => "STUDIO_VISION_API_KEY"
        };
        string keyStatus = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(envVar)) ? "set" : "not set";

        Console.WriteLine($"Provider : {displayName}");
        Console.WriteLine($"Model    : {model}");
        Console.WriteLine($"Endpoint : {endpoint}");
        Console.WriteLine($"API Key  : {keyStatus}");

        Console.WriteLine();
        Console.WriteLine("Run \"provider vision config\" to configure.");
    }

    private static bool ResetVision()
    {
        ProjectWorkspace.SelectedVisionProvider = null;
        ProjectWorkspace.SelectedVisionModel = null;
        ProjectWorkspace.SelectedVisionEndpoint = null;
        ProjectWorkspace.SaveWorkspace();
        Console.WriteLine("Vision configuration reset to defaults (Gemini / gemini-3.5-flash).");
        return true;
    }

    private static string FormatModelDisplay(ModelInfo model) =>
        model.IsFree ? $"{model.Id} [FREE]" : model.Id;

    private static string StripFreeTag(string display) =>
        display.EndsWith(" [FREE]", StringComparison.Ordinal)
            ? display[..^" [FREE]".Length]
            : display;
}
