param(
    [Parameter(Mandatory = $true)][string]$SourcePath,
    [Parameter(Mandatory = $true)][string]$UpstreamRepository,
    [Parameter(Mandatory = $true)][string]$UpstreamRef,
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Dav1dTag = '1.5.4',
    # FFmpeg release (tag n<version>). 8.1.2 is the selected FFmpegInteropX ref's own pin; any other
    # reviewed release replaces the Libs/ffmpeg gitlink with that tag's commit, like dav1d below.
    [ValidateSet('8.1.2', '9.1')][string]$FfmpegVersion = '8.1.2',
    # Names the reviewed FFmpeg source patch set (scripts/ffmpeg-native-patches); empty = unpatched.
    [ValidatePattern('^(p[1-9][0-9]*)?$')][string]$PatchRevision = ''
)

$ErrorActionPreference = 'Stop'
$SourcePath = (Resolve-Path $SourcePath).Path
# NuGet normalizes a two-part version (9.1 -> 9.1.0); name the package the way NuGet writes it.
$packageFfmpegVersion = if ($FfmpegVersion -match '^\d+\.\d+$') { "$FfmpegVersion.0" } else { $FfmpegVersion }
$version = "$packageFfmpegVersion-bale.dav1d.$Dav1dTag"
$tag = "native-ffmpeg-$FfmpegVersion-dav1d-$Dav1dTag"
# Reviewed commits of each FFmpeg release tag (peeled). A moved tag fails the build.
$ffmpegCommits = @{
    '8.1.2' = '38b88335f99e76ed89ff3c93f877fdefce736c13'
    '9.1'   = '74e4393595cf2b5857f0da925c4e0dd74ea306e5'
}
if ($PatchRevision) {
    $version += ".$PatchRevision"
    $tag += "-$PatchRevision"
}
$output = Join-Path $SourcePath 'Output/NuGet'
New-Item -ItemType Directory -Force $output | Out-Null

function Invoke-Git {
    param([string]$Directory, [string[]]$GitArguments)
    $result = & git -C $Directory @GitArguments
    if ($LASTEXITCODE -ne 0) { throw "git failed: $($GitArguments[0])" }
    return $result
}

function Get-SubmodulePins {
    $pins = @{}
    foreach ($line in (Invoke-Git $SourcePath @('submodule', 'status', '--recursive'))) {
        if ($line -notmatch '^[ +]([0-9a-f]{40}) ([^ ]+)') { throw "Uninitialized or conflicted submodule: $line" }
        $pins[$Matches[2]] = $Matches[1]
    }
    return $pins
}

$upstreamCommit = Invoke-Git $SourcePath @('rev-parse', 'HEAD')
$before = Get-SubmodulePins
# The FFmpeg version identifies the native FFmpeg ABI/source, independently of the interop wrapper.
$originalFfmpeg = $before['Libs/ffmpeg']
$ffmpeg = Join-Path $SourcePath 'Libs/ffmpeg'
if ($FfmpegVersion -eq '8.1.2') {
    if ($originalFfmpeg -ne $ffmpegCommits['8.1.2']) { throw 'This package version requires the upstream 8.1.2 FFmpeg revision' }
}
else {
    Invoke-Git $ffmpeg @('fetch', 'origin', "refs/tags/n${FfmpegVersion}:refs/tags/n${FfmpegVersion}")
    $ffmpegCommit = Invoke-Git $ffmpeg @('rev-parse', "refs/tags/n$FfmpegVersion`^{commit}")
    if ($ffmpegCommit -ne $ffmpegCommits[$FfmpegVersion]) { throw "The FFmpeg n$FfmpegVersion tag no longer resolves to the reviewed commit" }
    Invoke-Git $ffmpeg @('checkout', '--detach', $ffmpegCommit)
}
$originalDav1d = $before['Libs/dav1d']
$dav1d = Join-Path $SourcePath 'Libs/dav1d'
Invoke-Git $dav1d @('fetch', 'origin', "refs/tags/${Dav1dTag}:refs/tags/${Dav1dTag}")
$dav1dCommit = Invoke-Git $dav1d @('rev-parse', "refs/tags/$Dav1dTag`^{commit}")
# Reviewed dav1d release commits. 1.5.5 defines __has_include_next for MSVC, which newer MSVC
# requires (1.5.4's compat stdatomic.h fails with C7780 there).
$dav1dCommits = @{
    '1.5.4' = '54706fc6bc0cdecab7e9593974a4039cc038fca7'
    '1.5.5' = '6c7bee685677fd997a431302be4fea8ea4017606'
}
if ($dav1dCommits.ContainsKey($Dav1dTag) -and $dav1dCommit -ne $dav1dCommits[$Dav1dTag]) {
    throw "The dav1d $Dav1dTag tag no longer resolves to the reviewed commit"
}
Invoke-Git $dav1d @('checkout', '--detach', $dav1dCommit)
$after = Get-SubmodulePins
if ($before.Count -ne $after.Count) { throw 'The submodule set changed' }
foreach ($path in $before.Keys) {
    if ($path -ne 'Libs/dav1d' -and $path -ne 'Libs/ffmpeg' -and $before[$path] -ne $after[$path]) {
        throw "Unexpected submodule change: $path"
    }
}
if ($after['Libs/ffmpeg'] -ne $ffmpegCommits[$FfmpegVersion]) { throw 'Unexpected FFmpeg revision' }
# No configure/build-script patches: only the dav1d (and a selected FFmpeg release's) gitlink differs from the ref.
Invoke-Git $SourcePath @('diff', '--exit-code', 'HEAD', '--', 'Build', 'Libs/build-scripts', 'Build-FFmpeg.ps1')

# Reviewed FFmpeg source patch sets: each names its patches and the only files they may change (no
# configure, build or other library changes); the source archive below is taken from the patched
# tree. An empty PatchRevision builds stock FFmpeg; the patch files stay in the repository for older pins.
$patchSets = @{
    # FFmpeg 8.1.2: libdav1d decodes into caller-supplied picture memory (zero-copy, retired with 9.1).
    'p1' = @{ Patches = @('0001-libdav1d-user-picture-buffers.patch'); Allowed = @('libavcodec/libdav1d.c') }
    # FFmpeg 9.1: libavutil counts the bytes held by the av_malloc family (av_bale_heap_bytes).
    'p2' = @{ Patches = @('0002-libavutil-heap-byte-count.patch'); Allowed = @('libavutil/mem.c', 'libavutil/mem.h') }
}
$patches = @()
$allowedPatchFiles = @()
if ($PatchRevision) {
    if (-not $patchSets.ContainsKey($PatchRevision)) { throw "Unknown FFmpeg source patch set: $PatchRevision" }
    $patches = @($patchSets[$PatchRevision].Patches | ForEach-Object { Get-Item (Join-Path $PSScriptRoot "ffmpeg-native-patches/$_") })
    $allowedPatchFiles = $patchSets[$PatchRevision].Allowed
}
Invoke-Git $ffmpeg @('diff', '--exit-code', 'HEAD') | Out-Null
foreach ($patch in $patches) {
    # A CRLF checkout of the patch (missing -text in .gitattributes) would not apply to LF sources.
    if ([IO.File]::ReadAllText($patch.FullName).Contains("`r")) { throw "FFmpeg source patch has CRLF line endings: $($patch.Name)" }
    Invoke-Git $ffmpeg @('apply', '--check', $patch.FullName) | Out-Null
    Invoke-Git $ffmpeg @('apply', $patch.FullName) | Out-Null
}
foreach ($line in @(Invoke-Git $ffmpeg @('status', '--porcelain', '--untracked-files=all'))) {
    if ($line -notmatch '^ M (.+)$' -or $allowedPatchFiles -notcontains $Matches[1]) {
        throw "FFmpeg source patches changed a disallowed path: $line"
    }
}

# Upstream runs relative tool installers and calls exit on failure; isolate its process.
Push-Location $SourcePath
try {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File ./Build-FFmpeg.ps1 `
        -WindowsTargets UWP -Platforms x64 -Configuration Release -SharedOrStatic shared `
        -Gpl disable -Encoders disable -Devices disable -Programs disable -DisableParallelBuilds
    if ($LASTEXITCODE -ne 0) { throw 'Upstream UWP x64 FFmpeg build failed' }
}
finally { Pop-Location }

$native = Join-Path $SourcePath 'Output/FFmpegUWP/x64'
# The DLL names carry each library's major version, which a new FFmpeg release may bump.
function Get-NativeDll([string]$Name) {
    $found = @(Get-ChildItem (Join-Path $native 'bin') -Filter "$Name-*.dll")
    if ($found.Count -ne 1) { throw "Expected one $Name DLL, found $($found.Count)" }
    return $found[0].FullName
}
& "$PSScriptRoot/check-dav1d-version.ps1" `
    -Bytes ([System.IO.File]::ReadAllBytes((Get-NativeDll 'avcodec'))) -ExpectedVersion $Dav1dTag
$config = Get-Content (Join-Path $SourcePath 'Intermediate/FFmpegUWP/x64/int/ffmpeg/config.h') -Raw
foreach ($disabled in @('GPL', 'VERSION3', 'NONFREE', 'LIBX264', 'LIBX265')) {
    if ($config -notmatch "(?m)^#define CONFIG_$disabled 0\s*$") { throw "CONFIG_$disabled is not disabled" }
}
$avutil = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes((Get-NativeDll 'avutil')))
foreach ($flag in @('--disable-gpl', '--disable-version3', '--disable-encoders', '--enable-shared', '--enable-libdav1d', 'LGPL version 2.1 or later')) {
    if (-not $avutil.Contains($flag)) { throw "Missing native configuration evidence: $flag" }
}
foreach ($flag in @('--enable-gpl', '--enable-version3', '--enable-nonfree', '--enable-libx264', '--enable-libx265')) {
    if ($avutil.Contains($flag)) { throw "Forbidden native configuration: $flag" }
}
Invoke-Git $SourcePath @('diff', '--exit-code', 'HEAD', '--', 'Build', 'Libs/build-scripts', 'Build-FFmpeg.ps1')

$sources = @(
    "Package: FFmpegInteropX.UWP.FFmpeg $version",
    "Release: $tag",
    "FFmpegInteropX repository: https://github.com/$UpstreamRepository",
    "Requested ref: $UpstreamRef",
    "FFmpegInteropX commit: $upstreamCommit",
    "Bale build scripts commit: $env:GITHUB_SHA",
    "dav1d tag: $Dav1dTag",
    "dav1d commit: $dav1dCommit",
    "Original dav1d commit: $originalDav1d",
    "FFmpeg release: $FfmpegVersion (commit $($after['Libs/ffmpeg']); the ref's own pin was $originalFfmpeg)",
    "FFmpeg source patch set: $(if ($PatchRevision) { $PatchRevision } else { 'none' })"
)
foreach ($patch in $patches) {
    $patchHash = (Get-FileHash $patch.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $sources += "  $($patch.Name) sha256 $patchHash (applied to Libs/ffmpeg; included as a release asset)"
    Copy-Item $patch.FullName (Join-Path $output $patch.Name)
}
$sources += @(
    '',
    'All submodule revisions (only dav1d and, for a selected FFmpeg release, ffmpeg changed from the selected FFmpegInteropX ref):'
)
foreach ($path in ($after.Keys | Sort-Object)) { $sources += "$path $($after[$path])" }
$sources += @('', 'Upstream submodule URLs:', (Get-Content (Join-Path $SourcePath '.gitmodules') -Raw),
    'Build: Build-FFmpeg.ps1 -WindowsTargets UWP -Platforms x64 -Configuration Release -SharedOrStatic shared -Gpl disable -Encoders disable -Devices disable -Programs disable -DisableParallelBuilds',
    'Compiler/SDK/tool defaults and FFmpegConfig.sh are unchanged from the selected upstream ref.',
    'x264, x265 and libvpx are checked out at their original pins but NOT built, linked or distributed.',
    'Packaging only: omit x86/ARM64 file globs from a copy of the upstream nuspec; add SOURCES.txt.',
    'Transport only: official GitHub mirrors replace FFmpeg/VideoLAN clone URLs; revisions are unchanged.',
    'dav1d is statically linked into avcodec; FFmpeg DLLs remain shared. Wrapper 2.1.0 is not rebuilt.')
$sources | Set-Content (Join-Path $output 'SOURCES.txt') -Encoding utf8
Copy-Item (Join-Path $SourcePath 'Intermediate/FFmpegUWP/x64/int/ffmpeg/ffbuild/config.log') (Join-Path $output 'ffmpeg-config.log')

# Keep upstream metadata, license/header/native assets and MSBuild targets. Its other-architecture
# file globs cannot match an intentionally x64-only build; this is not a decoder/config change.
[xml]$spec = Get-Content (Join-Path $SourcePath 'Build/FFmpegInteropX.UWP.FFmpeg.nuspec') -Raw
foreach ($file in @($spec.package.files.file)) {
    if ($file.src -match '\\(x86|ARM64)\\') { [void]$file.ParentNode.RemoveChild($file) }
}
$provenance = $spec.CreateElement('file', $spec.DocumentElement.NamespaceURI)
$provenance.SetAttribute('src', '..\Output\NuGet\SOURCES.txt')
$provenance.SetAttribute('target', '')
[void]$spec.package.files.AppendChild($provenance)
$nuspec = Join-Path $SourcePath 'Build/Bale.UWP.FFmpeg.nuspec'
$spec.Save($nuspec)
& nuget.exe pack $nuspec -Version $version `
    -Properties "id=FFmpegInteropX.UWP.FFmpeg;repositoryUrl=https://git.ffmpeg.org/ffmpeg.git;repositoryCommit=$($after['Libs/ffmpeg']);winsdk=10.0.17763.0;NoWarn=NU5128" `
    -OutputDirectory $output
if ($LASTEXITCODE -ne 0) { throw 'Native NuGet packaging failed' }
$package = Join-Path $output "FFmpegInteropX.UWP.FFmpeg.$version.nupkg"
$hash = (Get-FileHash $package -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([System.IO.Path]::GetFileName($package))" | Set-Content "$package.sha256" -Encoding ascii

# Distribute corresponding source alongside the DLL package, without build outputs, downloaded
# tools, .git credentials or unused GPL encoder sources. All built dependency sources are retained.
$sourceArchive = Join-Path $output 'ffmpeg-native-sources.tar.gz'
& tar.exe -czf $sourceArchive --exclude=.git --exclude=./Output --exclude=./Intermediate --exclude=./Tools `
    --exclude=./Libs/x264 --exclude=./Libs/x265 --exclude=./Libs/libvpx -C $SourcePath .
if ($LASTEXITCODE -ne 0) { throw 'Corresponding source archive failed' }
Write-Output "Package SHA256: $hash"
if ($env:GITHUB_OUTPUT) {
    "release_tag=$tag" >> $env:GITHUB_OUTPUT
    "package_sha256=$hash" >> $env:GITHUB_OUTPUT
}
