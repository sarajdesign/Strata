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

            default:
                Console.WriteLine($"Unknown provider subcommand '{args[0]}'.");
                Console.WriteLine("Usage: provider [list|config|reset|check]");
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

        // Header
        string fmt = $" {{0}} {{1}} {{2,-{nameWidth}}}  {{3,-{modelWidth}}}  {{4,-{keyWidth}}}";
        Console.WriteLine(string.Format(fmt, "", "", "Provider", "Model", "Key"));
        Console.WriteLine(string.Format(fmt, "", "", new string('-', nameWidth), new string('-', modelWidth), new string('-', keyWidth)));

        for (int i = 0; i < all.Count; i++)
        {
            var provider = all[i];
            string marker = provider.Name.Equals(selected?.Name, StringComparison.OrdinalIgnoreCase) ? "*" : " ";
            string name = FormatProviderName(provider);
            string pm = GetDisplayModel(provider);
            string keyStatus = provider.IsConfigured ? "key set" : "no key";
            Console.WriteLine(string.Format(fmt, marker, i, name, pm, keyStatus));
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
            else
            {
                ProjectWorkspace.SelectedProviderEndpoint = null;
                Console.WriteLine("Using default endpoint.");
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
            Console.WriteLine("No models fetched from API.");
            Console.WriteLine($"Model {currentModel ?? "(none)"} preserved.");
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

    private static List<ModelInfo>? TryFetchModels(string? endpoint, string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return null;

        try
        {
            string modelsUrl;
            if (endpoint.EndsWith("/chat/completions"))
                modelsUrl = endpoint[..^"/chat/completions".Length] + "/models";
            else if (!endpoint.EndsWith("/models"))
                modelsUrl = endpoint.TrimEnd('/') + "/models";
            else
                modelsUrl = endpoint;

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            if (!string.IsNullOrWhiteSpace(apiKey))
                client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
            string json = client.GetStringAsync(modelsUrl).GetAwaiter().GetResult();

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("data", out JsonElement data))
            {
                var models = new List<ModelInfo>();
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
                return models.Count > 0 ? models : null;
            }
        }
        catch
        {
        }

        return null;
    }

    private static string FormatModelDisplay(ModelInfo model) =>
        model.IsFree ? $"{model.Id} [FREE]" : model.Id;

    private static string StripFreeTag(string display) =>
        display.EndsWith(" [FREE]", StringComparison.Ordinal)
            ? display[..^" [FREE]".Length]
            : display;
}
