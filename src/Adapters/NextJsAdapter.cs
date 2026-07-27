namespace Studio.Adapters;

public sealed class NextJsAdapter : BaseAdapter
{
    public override string TargetName => "nextjs";
    public override string DisplayName => "Next.js (App Router + TypeScript)";
    public override IReadOnlyList<string> Aliases => ["next", "next.js"];
    public override IReadOnlyList<string> SupportedFeatures =>
        ["pages", "layouts", "server-components", "api-routes", "typescript", "css-modules"];

    public override bool SupportsPage => true;

    public override string GetSystemPromptExtension() =>
        """
        ## Next.js Conventions
        - Use App Router (app/ directory) — never Pages Router
        - Use CSS Modules (*.module.css) for component styling
        - Components in src/components/<Name>/<Name>.tsx + <Name>.module.css
        - Pages in app/page.tsx, layouts in app/layout.tsx
        - Server Components by default; add 'use client' only for interactivity
        - Export components as default exports
        - Define props with TypeScript interfaces
        - Place API routes in app/api/<name>/route.ts
        - Use the `next/navigation` and `next/image` packages
        - Run `npx next build` to verify — fix all errors
        - Start dev server with `npx next dev --port 3000` (background:true)
        """;

    public override IReadOnlyList<(string FilePath, string Content)> GetScaffoldFiles(string projectName)
    {
        string name = Path.GetFileName(projectName).Replace(" ", "-").ToLowerInvariant();
        string pkg = "{" +
            "\n  \"name\": \"" + name + "\"," +
            "\n  \"version\": \"0.1.0\"," +
            "\n  \"private\": true," +
            "\n  \"scripts\": {" +
            "\n    \"dev\": \"next dev\"," +
            "\n    \"build\": \"next build\"," +
            "\n    \"start\": \"next start\"" +
            "\n  }," +
            "\n  \"dependencies\": {" +
            "\n    \"next\": \"^15.0.0\"," +
            "\n    \"react\": \"^19.0.0\"," +
            "\n    \"react-dom\": \"^19.0.0\"" +
            "\n  }," +
            "\n  \"devDependencies\": {" +
            "\n    \"@types/node\": \"^22.0.0\"," +
            "\n    \"@types/react\": \"^19.0.0\"," +
            "\n    \"@types/react-dom\": \"^19.0.0\"," +
            "\n    \"typescript\": \"^5.6.0\"" +
            "\n  }" +
            "\n}";
        string tsconfig = "{" +
            "\n  \"compilerOptions\": {" +
            "\n    \"target\": \"ES2017\"," +
            "\n    \"lib\": [\"dom\", \"dom.iterable\", \"esnext\"]," +
            "\n    \"allowJs\": true," +
            "\n    \"skipLibCheck\": true," +
            "\n    \"strict\": true," +
            "\n    \"noEmit\": true," +
            "\n    \"esModuleInterop\": true," +
            "\n    \"module\": \"esnext\"," +
            "\n    \"moduleResolution\": \"bundler\"," +
            "\n    \"resolveJsonModule\": true," +
            "\n    \"isolatedModules\": true," +
            "\n    \"jsx\": \"preserve\"," +
            "\n    \"incremental\": true," +
            "\n    \"plugins\": [{ \"name\": \"next\" }]," +
            "\n    \"paths\": { \"@/*\": [\"./src/*\"] }" +
            "\n  }," +
            "\n  \"include\": [\"next-env.d.ts\", \"**/*.ts\", \"**/*.tsx\", \".next/types/**/*.ts\"]," +
            "\n  \"exclude\": [\"node_modules\"]" +
            "\n}";
        return
        [
            ("package.json", pkg),
            ("tsconfig.json", tsconfig),
            ("next.config.ts",
                "import type { NextConfig } from 'next'\n" +
                "\n" +
                "const nextConfig: NextConfig = {}\n" +
                "\n" +
                "export default nextConfig\n"),
            ("app/layout.tsx",
                "import type { Metadata } from 'next'\n" +
                "import type { ReactNode } from 'react'\n" +
                "\n" +
                "export const metadata: Metadata = {\n" +
                "  title: '" + name + "',\n" +
                "}\n" +
                "\n" +
                "export default function RootLayout({ children }: { children: ReactNode }) {\n" +
                "  return (\n" +
                "    <html lang=\"en\">\n" +
                "      <body>{children}</body>\n" +
                "    </html>\n" +
                "  )\n" +
                "}\n"),
            ("app/page.tsx",
                "export default function Home() {\n" +
                "  return (\n" +
                "    <main>\n" +
                "      <h1>" + name + "</h1>\n" +
                "    </main>\n" +
                "  )\n" +
                "}\n"),
            ("app/globals.css",
                "* {\n" +
                "  margin: 0;\n" +
                "  padding: 0;\n" +
                "  box-sizing: border-box;\n" +
                "}\n" +
                "\n" +
                "body {\n" +
                "  font-family: Inter, system-ui, -apple-system, sans-serif;\n" +
                "}\n"),
        ];
    }
}
