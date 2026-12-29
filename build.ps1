param([switch]$Tests)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force bin | Out-Null
    $wheel = Join-Path $PSScriptRoot 'bin\ffmpeg.whl'
    $url = 'https://files.pythonhosted.org/packages/d9/07/73b19acba7237928a8199c5526d9370b842bf51db457c4cbe835d7d2b9cd/imageio_ffmpeg-0.8.2-py3-none-win_amd64.whl'
    $sha = 'C5D528E1DAA9C17C71D7A600C31E1A0983CA739A20DD014159B2B7431B0B1EA7'
    if (!(Test-Path -LiteralPath $wheel)) {
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$wheel.part"
        if ((Get-FileHash "$wheel.part").Hash -ne $sha) {throw 'Invalid FFmpeg archive checksum'}
        Move-Item -LiteralPath "$wheel.part" -Destination $wheel
    }
    if ((Get-FileHash $wheel).Hash -ne $sha) {throw 'Invalid FFmpeg archive checksum'}
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($wheel)
    try {
        $entry = $archive.GetEntry('imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe')
        $inputStream = $entry.Open()
        try {
            $file = [IO.File]::Create((Join-Path $PSScriptRoot 'bin\video.gz'))
            try {
                $gzip = New-Object IO.Compression.GZipStream($file,[IO.Compression.CompressionMode]::Compress)
                try { $inputStream.CopyTo($gzip) } finally { $gzip.Dispose() }
            } finally { $file.Dispose() }
        } finally { $inputStream.Dispose() }
    } finally { $archive.Dispose() }
    $fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    $options = @('/nologo','/optimize+','/platform:x64','/codepage:65001')
    if ($Tests) {
        $options += @('/target:exe','/out:bin\Test.exe','/main:Test')
    } else {
        $options += @('/target:winexe','/out:bin\Loopcut.exe','/main:Program')
    }
    $options += @("/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll","/r:$fx\System.Xaml.dll","/r:$fx\System.Drawing.dll")
    $options += @('/resource:src\Main.xaml,Main.xaml','/resource:src\demo.gif,demo.gif','/win32icon:src\loopcut.ico','/resource:bin\video.gz,video.gz','/resource:src\ffmpeg-license.txt,ffmpeg-license.txt')
    $options += (Get-ChildItem -Path 'src\*.cs').FullName
    if ($Tests) { $options += 'tests\Test.cs' }
    & "$fx\csc.exe" @options
    if ($LASTEXITCODE -ne 0) {throw 'Compilation failed'}
    if ($Tests) {
        Copy-Item -LiteralPath 'src\demo.gif','tests\alpha.gif','tests\noise.gif' -Destination bin
        New-Item -ItemType File -Force bin\heavy.test | Out-Null
        Set-Location bin
        & .\Test.exe
        if ($LASTEXITCODE -ne 0) {throw 'Tests failed'}
    } else {Write-Host 'Built bin\Loopcut.exe'}
} finally { Pop-Location }
