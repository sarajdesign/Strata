namespace Studio.Adapters;

public sealed class VueAdapter : BaseAdapter
{
    public override string TargetName => "vue";
    public override string DisplayName => "Vue 3 (Vite + TypeScript)";
    public override IReadOnlyList<string> Aliases => ["vue3", "vue-ts", "nuxt"];
    public override IReadOnlyList<string> SupportedFeatures =>
        ["components", "sfc", "composition-api", "props", "typescript", "scoped-styles"];

    public override string GetSystemPromptExtension() =>
        """
        ## Vue 3 Conventions
        - Use Single File Components (*.vue) with <script setup lang="ts"> + <template> + <style scoped>
        - Use Composition API (<script setup>) — never Options API
        - Props defined with defineProps<{ ... }>()
        - Emits defined with defineEmits<{ ... }>()
        - Components in src/components/<Name>.vue
        - Views/pages in src/views/<Name>.vue
        - Composables in src/composables/use<Name>.ts
        - Use `<style scoped>` for component styles — never global CSS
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
            "\n    \"build\": \"vue-tsc && vite build\"," +
            "\n    \"preview\": \"vite preview\"" +
            "\n  }," +
            "\n  \"dependencies\": {" +
            "\n    \"vue\": \"^3.5.0\"" +
            "\n  }," +
            "\n  \"devDependencies\": {" +
            "\n    \"@vitejs/plugin-vue\": \"^5.1.0\"," +
            "\n    \"typescript\": \"^5.6.0\"," +
            "\n    \"vite\": \"^6.0.0\"," +
            "\n    \"vue-tsc\": \"^2.1.0\"" +
            "\n  }" +
            "\n}";
        string tsconfig = "{" +
            "\n  \"compilerOptions\": {" +
            "\n    \"target\": \"ES2020\"," +
            "\n    \"useDefineForClassFields\": true," +
            "\n    \"module\": \"ESNext\"," +
            "\n    \"lib\": [\"ES2020\", \"DOM\", \"DOM.Iterable\"]," +
            "\n    \"skipLibCheck\": true," +
            "\n    \"moduleResolution\": \"bundler\"," +
            "\n    \"allowImportingTsExtensions\": true," +
            "\n    \"isolatedModules\": true," +
            "\n    \"moduleDetection\": \"force\"," +
            "\n    \"noEmit\": true," +
            "\n    \"jsx\": \"preserve\"," +
            "\n    \"strict\": true," +
            "\n    \"noUnusedLocals\": true," +
            "\n    \"noUnusedParameters\": true" +
            "\n  }," +
            "\n  \"include\": [\"src/**/*.ts\", \"src/**/*.vue\"]" +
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
                "import vue from '@vitejs/plugin-vue'\n" +
                "\n" +
                "export default defineConfig({\n" +
                "  plugins: [vue()],\n" +
                "})\n"),
            ("tsconfig.json", tsconfig),
            ("src/vite-env.d.ts",
                "/// <reference types=\"vite/client\" />\n" +
                "declare module '*.vue' {\n" +
                "  import type { DefineComponent } from 'vue'\n" +
                "  const component: DefineComponent<{}, {}, any>\n" +
                "  export default component\n" +
                "}\n"),
            ("src/main.ts",
                "import { createApp } from 'vue'\n" +
                "import App from './App.vue'\n" +
                "\n" +
                "createApp(App).mount('#app')\n"),
            ("src/App.vue",
                "<script setup lang=\"ts\">\n" +
                "</script>\n" +
                "\n" +
                "<template>\n" +
                "  <div>\n" +
                "    <h1>" + name + "</h1>\n" +
                "  </div>\n" +
                "</template>\n" +
                "\n" +
                "<style scoped>\n" +
                "* {\n" +
                "  margin: 0;\n" +
                "  padding: 0;\n" +
                "  box-sizing: border-box;\n" +
                "}\n" +
                "\n" +
                "body {\n" +
                "  font-family: Inter, system-ui, -apple-system, sans-serif;\n" +
                "}\n" +
                "</style>\n"),
        ];
    }
}
