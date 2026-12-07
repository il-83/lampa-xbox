<#
.SYNOPSIS
    Builds the Lampa web bundle and copies it into the UWP project.

.DESCRIPTION
    The stock gulpfile does not expose a one-shot "build everything" task:
    `pack_github` expects dest\app.js to exist already. This script appends a
    temporary `build_uwp` task to a copy of the gulpfile, runs it, then removes
    the temporary file. The Lampa checkout itself is left untouched apart from
    ignored build output (dest\, build\).

.PARAMETER LampaRepo
    Path to the Lampa source checkout. Default: ..\lampa-uwp next to this repo.

.PARAMETER SkipInstall
    Skip npm install and assume node_modules already exists.

.EXAMPLE
    pwsh .\scripts\prepare-lampa.ps1 -LampaRepo C:\dev\lampa-uwp
#>
[CmdletBinding()]
param(
    [string]$LampaRepo,
    [switch]$SkipInstall
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot

if (-not $LampaRepo) {
    $LampaRepo = Join-Path (Split-Path -Parent $repoRoot) 'lampa-uwp'
}

$LampaRepo = (Resolve-Path $LampaRepo).Path
$destination = Join-Path $repoRoot 'src\LampaXbox\Web\lampa'
$tempGulpfile = Join-Path $LampaRepo 'gulpfile.uwp.js'

Write-Host "Lampa repo : $LampaRepo"
Write-Host "Destination: $destination"

Push-Location $LampaRepo
try {
    if (-not $SkipInstall -and -not (Test-Path (Join-Path $LampaRepo 'node_modules'))) {
        Write-Host 'Installing npm dependencies...'
        npm install
        if ($LASTEXITCODE -ne 0) { throw "npm install failed with exit code $LASTEXITCODE" }
    }

    Remove-Item (Join-Path $LampaRepo 'build\github\lampa') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $LampaRepo 'dest\app.js') -Force -ErrorAction SilentlyContinue

    $original = Get-Content (Join-Path $LampaRepo 'gulpfile.js') -Raw

    $addition = @'

function wait_for_app(done) {
    const started = Date.now();
    const timer = setInterval(() => {
        if (fs.existsSync(dstFolder + 'app.js') && fs.statSync(dstFolder + 'app.js').size > 0) {
            clearInterval(timer);
            done();
        } else if (Date.now() - started > 120000) {
            clearInterval(timer);
            done(new Error('Timed out waiting for dest/app.js'));
        }
    }, 100);
}
exports.build_uwp = series(merge, wait_for_app, sass_task, lang_task, sync_github, uglify_task, public_github, write_manifest, index_github);
'@

    [System.IO.File]::WriteAllText(
        $tempGulpfile,
        $original + $addition,
        (New-Object System.Text.UTF8Encoding($false)))

    Write-Host 'Building Lampa (gulp build_uwp)...'
    npx gulp --gulpfile gulpfile.uwp.js build_uwp
    if ($LASTEXITCODE -ne 0) { throw "gulp build_uwp failed with exit code $LASTEXITCODE" }

    $source = Join-Path $LampaRepo 'build\github\lampa'
    if (-not (Test-Path (Join-Path $source 'index.html'))) {
        throw "Build output not found: $source\index.html"
    }

    if (Test-Path $destination) {
        Remove-Item $destination -Recurse -Force
    }

    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    Copy-Item (Join-Path $source '*') $destination -Recurse -Force

    # Keep the folder in git even though generated assets are ignored.
    New-Item -ItemType File -Path (Join-Path $destination '.gitkeep') -Force | Out-Null

    Write-Host "Done. Lampa assets copied to $destination"
}
finally {
    Remove-Item $tempGulpfile -Force -ErrorAction SilentlyContinue
    Pop-Location
}
