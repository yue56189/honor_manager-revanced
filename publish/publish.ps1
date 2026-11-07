param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$project = Join-Path $PSScriptRoot "..\src\ECController.App\ECController.App.csproj"
$output = Join-Path $PSScriptRoot "..\publish\output"

dotnet publish $project `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $output
