# KiotaUiClient

> [!IMPORTANT]
> **KiotaUiClient is now part of [DevToolsHub](https://github.com/archteck/DevToolsHub)**, as the *API client generator* tool, and this repository is archived.
> The releases below still work, but new features and fixes only go to DevToolsHub. DevToolsHub reads your KiotaUiClient settings the first time you open the tool.

KiotaUiClient is a desktop application built with Avalonia UI that provides a graphical interface for Microsoft's Kiota OpenAPI SDK generator. This tool simplifies the process of generating API client code from OpenAPI specifications.
## Overview
This application allows you to:
- Generate client code for various programming languages from OpenAPI specifications
- Update existing client code
- Refresh client code from an existing kiota-lock.json file

<p align="center"><img src="docs/images/kiota-main.png" width="820" alt="KiotaUiClient main window: a C# client generated from an OpenAPI URL, with the kiota-lock.json banner, the colour-coded log and the equivalent kiota command" /></p>

## Requirements
- .NET 11.0
- Microsoft.OpenAPI.Kiota (installed automatically by the application)

## Installation
Download a Release for you OS (Windows/Mac/Linux) or build it yourself:

Steps to build (requires the .NET 11 SDK):
```bash
git clone --recurse-submodules https://github.com/archteck/KiotaUiClient.git
cd KiotaUiClient
dotnet build
dotnet test
dotnet run --project src/KiotaUiClient
```
The update code comes from [AppKit](https://github.com/archteck/AppKit), a git submodule in `external/AppKit`. In an existing clone run `git submodule update --init`.

## Usage
The application interface includes several fields that correspond to Kiota's command-line options:
### Input Fields
- **URL**: The URL or file path to the OpenAPI description (required)
- **Namespace**: The namespace for the generated code
- **Client Name**: The name of the generated client class
- **Language**: The target programming language for code generation
    - Supported languages: C#, Dart, Go, HTTP, Java, PHP, Python, Ruby, TypeScript (Swift and Shell/CLI were removed from Kiota in v1.28)

- **Access Modifier**: The type access modifier (C# only)
    - Options: Public, Internal, Protected

- **Destination Folder**: The output folder where generated code will be placed (required)

- **Filter endpoints (optional)**: include/exclude path patterns, one per line (e.g. `/users/**`, `/orders/{id}#GET`), passed to Kiota as `--include-path` / `--exclude-path`. **Choose endpoints...** reads the paths with `kiota show` and lets you tick them in a tree (pre-ticked from an existing kiota-lock.json); the selection is turned into include or exclude patterns.

  <p align="center"><img src="docs/images/kiota-picker.png" width="520" alt="Endpoint picker: the paths from kiota show in a tree with tri-state checkboxes, and the include/exclude patterns the selection produces" /></p>

### Productivity
- **Recent clients**: every successful generation is remembered (last 10). Pick one from the list to fill the whole form again.
- **kiota-lock.json detection**: choosing a destination folder that already holds a client shows what is there and fills the empty fields from the lock file (including include/exclude patterns, which Refresh now keeps).
- **Equivalent command**: the `kiota generate` command for the current form is shown live and can be copied for scripts or CI.
- **Drag and drop**: drop an OpenAPI file to use it as the source, or a folder to use it as the destination.
- **Open folder / Copy / Clear** next to the log; errors, warnings and successes are coloured.
- **Theme**: View → Theme → System, Light or Dark (remembered).
- **App updates** live in the Help menu; when a new version exists, a banner offers *Update & relaunch*.

### Actions
- **Browse**: Select a destination folder
- **Generate Client**: Generate a new API client
- **Update Client**: Update an existing client with the latest version of Kiota
- **Refresh Client**: Regenerate a client using configuration from kiota-lock.json, if language and access modifier(C# only) provided it will use that instead of the values in kiota-lock.json

## How It Works
1. The application manages Kiota's installation using .NET's global tool system
2. When generating a client, the application validates your inputs and calls Kiota with appropriate command-line arguments
3. The application displays the output from Kiota in the status area

## Examples
### Generating a C# Client
1. Enter the OpenAPI description URL (e.g., `https://api.example.com/openapi.json`)
2. Set the namespace (e.g., `Example.Api.Client`)
3. Set the client name (e.g., `ExampleClient`)
4. Select "C#" as the language
5. Choose an access modifier (e.g., "Public"), only if C#
6. Select a destination folder
7. Click "Generate Client"

### Updating an Existing Client
If you've previously generated a client and have a kiota-lock.json file:
1. Select the folder containing your existing client code
2. Click "Update Client(Kiota Version)"

### Refreshing an Existing Client
If you've previously generated a client and have a kiota-lock.json file:
1. Select the folder containing your existing client code
2. Click "Refresh Client"

### Disclaimer
I don't own Kiota, Kiota is a Microsoft tool, this is just a UI to consume the tool, I think the tool is so good, but some people are more used to use UI to generate the API SDK/Client.

## License
See the [LICENSE](LICENSE) file for details.

