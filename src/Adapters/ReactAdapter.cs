namespace Studio.Adapters;

public sealed class CodeAdapter : BaseAdapter
{
    public override string TargetName => "code";
    public override string DisplayName => "Code (Vite + TypeScript)";
    public override IReadOnlyList<string> Aliases => ["vite", "react", "react-ts"];
    public override IReadOnlyList<string> SupportedFeatures =>
        ["components", "props", "css-modules", "hooks", "typescript", "jsx"];

    public override string GetSystemPromptExtension() =>
        """
        ## Code Conventions (React + TypeScript)
        - Use CSS Modules (*.module.css) for styling — never inline styles or plain CSS files
        - Every component gets a dedicated directory: src/components/<Name>/<Name>.tsx + <Name>.module.css
        - Export components as default exports
        - Define props with TypeScript interfaces (I<Name>Props convention)
        - Use functional components with hooks — no class components
        - Import React types from 'react': `import type { FC, ReactNode } from 'react'`
        - Place reusable types in src/types/
        - Place utility functions in src/utils/
        - Use async/await over .then() chains
        - Run `npx vite build` to verify — fix all TypeScript and build errors
        - Start dev server with `npx vite --host 0.0.0.0 --port 3000` (background:true)
        """;

    public override IReadOnlyList<(string FilePath, string Content)> GetScaffoldFiles(string projectName)
    {
        string name = Path.GetFileName(projectName).Replace(" ", "-").ToLowerInvariant();
        return
        [
            ($"package.json",
              $$"""
              {
                "name": "{{name}}",
                "private": true,
                "version": "0.0.0",
                "type": "module",
                "scripts": {
                  "dev": "vite",
                  "build": "tsc && vite build",
                  "preview": "vite preview"
                },
                "dependencies": {
                  "react": "^19.0.0",
                  "react-dom": "^19.0.0"
                },
                "devDependencies": {
                  "@types/react": "^19.0.0",
                  "@types/react-dom": "^19.0.0",
                  "@vitejs/plugin-react": "^4.3.0",
                  "typescript": "^5.6.0",
                  "vite": "^6.0.0"
                }
              }
              """),
            ($"index.html", "<!DOCTYPE html>\n<html lang=\"en\">\n  <head>\n    <meta charset=\"UTF-8\" />\n    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />\n    <title>" + name + @"</title>
  </head>
  <body>
    <div id=""root""></div>
    <script type=""module"" src=""/src/main.tsx""></script>
  </body>
</html>"),
            ($"vite.config.ts", @"import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
})
"),
            ($"tsconfig.json", @"{
  ""compilerOptions"": {
    ""target"": ""ES2020"",
    ""useDefineForClassFields"": true,
    ""lib"": [""ES2020"", ""DOM"", ""DOM.Iterable""],
    ""module"": ""ESNext"",
    ""skipLibCheck"": true,
    ""moduleResolution"": ""bundler"",
    ""allowImportingTsExtensions"": true,
    ""isolatedModules"": true,
    ""moduleDetection"": ""force"",
    ""noEmit"": true,
    ""jsx"": ""react-jsx"",
    ""strict"": true,
    ""noUnusedLocals"": true,
    ""noUnusedParameters"": true,
    ""noFallthroughCasesInSwitch"": true,
    ""forceConsistentCasingInFileNames"": true
  },
  ""include"": [""src""]
}"),
            ($"src/vite-env.d.ts", @"/// <reference types=""vite/client"" />
"),
            ($"src/main.tsx", @"import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import App from './App'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
"),
            ($"src/App.tsx", @"import type { FC } from 'react'
import './App.module.css'

const App: FC = () => {
  return (
    <div>
      <h1>" + name + @"</h1>
    </div>
  )
}

export default App
"),
            ($"src/App.module.css", @"* {
  margin: 0;
  padding: 0;
  box-sizing: border-box;
}

body {
  font-family: Inter, system-ui, -apple-system, sans-serif;
  -webkit-font-smoothing: antialiased;
}
"),
        ];
    }
}
