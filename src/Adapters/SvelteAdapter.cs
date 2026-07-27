namespace Studio.Adapters;

public sealed class SvelteAdapter : BaseAdapter
{
    public override string TargetName => "svelte";
    public override string DisplayName => "Svelte 5 (Vite + TypeScript)";
    public override IReadOnlyList<string> Aliases => ["sveltekit", "svelte5"];
    public override IReadOnlyList<string> SupportedFeatures =>
        ["components", "runes", "stores", "typescript", "scoped-styles"];

    public override string GetSystemPromptExtension() =>
        """
        ## Svelte 5 Conventions
        - Use Svelte 5 runes ($state, $derived, $effect) — never Svelte 4 stores or exports
        - Single File Components (*.svelte) with <script lang="ts"> + <template> + <style>
        - Components in src/lib/components/<Name>.svelte
        - Props with let { prop1, prop2 }: Type = $props()
        - Reactive state with let count = $state(0)
        - Computed values with let doubled = $derived(count * 2)
        - Styles are scoped by default in .svelte files
        - Run `npx vite build` to verify — fix all errors
        - Start dev server with `npx vite --host 0.0.0.0 --port 3000` (background:true)
        """;

    public override IReadOnlyList<(string FilePath, string Content)> GetScaffoldFiles(string projectName)
    {
        string name = Path.GetFileName(projectName).Replace(" ", "-").ToLowerInvariant();
        string pkg = "{" +
            "\n  \"name\": \"" + name + "\"," +
            "\n  \"private\": true," +
            "\n  \"version\": \"0.0.0\"," +
            "\n  \"type\": \"module\"," +
            "\n  \"scripts\": {" +
            "\n    \"dev\": \"vite\"," +
            "\n    \"build\": \"vite build\"," +
            "\n    \"preview\": \"vite preview\"" +
            "\n  }," +
            "\n  \"dependencies\": {}," +
            "\n  \"devDependencies\": {" +
            "\n    \"@sveltejs/vite-plugin-svelte\": \"^4.0.0\"," +
            "\n    \"svelte\": \"^5.0.0\"," +
            "\n    \"svelte-check\": \"^4.0.0\"," +
            "\n    \"typescript\": \"^5.6.0\"," +
            "\n    \"vite\": \"^6.0.0\"" +
            "\n  }" +
            "\n}";
        string tsconfig = "{" +
            "\n  \"compilerOptions\": {" +
            "\n    \"target\": \"ESNext\"," +
            "\n    \"useDefineForClassFields\": true," +
            "\n    \"module\": \"ESNext\"," +
            "\n    \"resolveJsonModule\": true," +
            "\n    \"allowJs\": true," +
            "\n    \"checkJs\": true," +
            "\n    \"isolatedModules\": true," +
            "\n    \"moduleDetection\": \"force\"," +
            "\n    \"noEmit\": true" +
            "\n  }," +
            "\n  \"include\": [\"src/**/*.ts\", \"src/**/*.svelte\"]" +
            "\n}";
        return
        [
            ("package.json", pkg),
            ("index.html",
                "<!DOCTYPE html>\n" +
                "<html lang=\"en\">\n" +
                "  <head>\n" +
                "    <meta charset=\"UTF-8\" />\n" +
                "    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />\n" +
                "    <title>" + name + "</title>\n" +
                "  </head>\n" +
                "  <body>\n" +
                "    <div id=\"app\"></div>\n" +
                "    <script type=\"module\" src=\"/src/main.ts\"></script>\n" +
                "  </body>\n" +
                "</html>"),
            ("vite.config.ts",
                "import { defineConfig } from 'vite'\n" +
                "import { svelte } from '@sveltejs/vite-plugin-svelte'\n" +
                "\n" +
                "export default defineConfig({\n" +
                "  plugins: [svelte()],\n" +
                "})\n"),
            ("tsconfig.json", tsconfig),
            ("svelte.config.js",
                "import { vitePreprocess } from '@sveltejs/vite-plugin-svelte'\n" +
                "\n" +
                "export default {\n" +
                "  preprocess: vitePreprocess(),\n" +
                "}\n"),
            ("src/main.ts",
                "import { mount } from 'svelte'\n" +
                "import App from './App.svelte'\n" +
                "\n" +
                "mount(App, { target: document.getElementById('app')! })\n"),
            ("src/App.svelte",
                "<script lang=\"ts\">\n" +
                "</script>\n" +
                "\n" +
                "<template>\n" +
                "  <div>\n" +
                "    <h1>" + name + "</h1>\n" +
                "  </div>\n" +
                "</template>\n" +
                "\n" +
                "<style>\n" +
                "  * {\n" +
                "    margin: 0;\n" +
                "    padding: 0;\n" +
                "    box-sizing: border-box;\n" +
                "  }\n" +
                "\n" +
                "  body {\n" +
                "    font-family: Inter, system-ui, -apple-system, sans-serif;\n" +
                "  }\n" +
                "</style>\n"),
        ];
    }
}
