@echo off
setlocal
pushd "%~dp0" || exit /b 1

set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo The x64 .NET Framework C# compiler was not found. 1>&2
    popd
    exit /b 1
)

if not exist "build\" (
    mkdir "build"
    if errorlevel 1 (
        popd
        exit /b 1
    )
)

"%CSC%" /nologo /warnaserror /target:winexe /platform:x64 /optimize+ "/out:build\ZBookMuteLeds.exe" "src\ZBookMuteLeds.cs"
if errorlevel 1 (
    popd
    exit /b 1
)

"%CSC%" /nologo /warnaserror /target:winexe /platform:x64 /optimize+ /define:CLASSIC "/out:build\ZBookMuteLeds.Classic.exe" "src\ZBookMuteLeds.cs"
set "BUILD_RESULT=%ERRORLEVEL%"
popd
exit /b %BUILD_RESULT%
