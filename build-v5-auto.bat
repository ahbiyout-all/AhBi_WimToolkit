@echo off
setlocal EnableExtensions
cd /d "%~dp0"

set "SRC_FILE=WimSplitter-v5.cs"
set "PATCH_NOTES=docs\patch_notes.md"
set "OUTPUT_DIR=dist"
set "APP_VERSION="
set "PATCH_VERSION="
set "VERSION_SOURCE="
set "EXIT_CODE=0"

if not exist "%SRC_FILE%" goto :NO_SOURCE
if not exist "%PATCH_NOTES%" goto :NO_PATCH_NOTES

for /f "tokens=2" %%A in ('findstr /r /c:"^### v[0-9][0-9]*\.[0-9][0-9]*\.[0-9][0-9]*" "%PATCH_NOTES%"') do (
    set "PATCH_VERSION=%%A"
    goto :PATCH_VERSION_FOUND
)

:PATCH_VERSION_FOUND
if not defined PATCH_VERSION goto :NO_PATCH_VERSION
set "PATCH_VERSION=%PATCH_VERSION:v=%"
set "APP_VERSION=%PATCH_VERSION%"

set "OUT_EXE=%OUTPUT_DIR%\AhBi_WimToolkit-v%APP_VERSION%.exe"
set "VERSION_SOURCE=%OUTPUT_DIR%\WimSplitterVersion.cs"

if not exist "wimlib\x64\wimlib-imagex.exe" goto :NO_WIMLIB
if not exist "wimlib\x64\libwim-15.dll" goto :NO_WIMLIB
if not exist "wimlib\x86\wimlib-imagex.exe" goto :NO_WIMLIB
if not exist "wimlib\x86\libwim-15.dll" goto :NO_WIMLIB
if not exist "wimlib\licenses\COPYING.GPLv3.txt" goto :NO_WIMLIB
if not exist "wimlib\licenses\COPYING.LGPL.txt" goto :NO_WIMLIB
if not exist "wimlib\licenses\COPYING.libdivsufsort-lite.txt" goto :NO_WIMLIB
if not exist "wimlib\source\wimlib-1.14.5.tar.gz" goto :NO_WIMLIB

set "CSC_PATH="
if exist "%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" set "CSC_PATH=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not defined CSC_PATH if exist "%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe" set "CSC_PATH=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not defined CSC_PATH goto :NO_CSC

if not exist "%OUTPUT_DIR%" mkdir "%OUTPUT_DIR%"
> "%VERSION_SOURCE%" echo using System.Reflection;
if errorlevel 1 goto :VERSION_FILE_FAILED
>> "%VERSION_SOURCE%" echo [assembly: AssemblyVersion^("%APP_VERSION%.0"^)]
if errorlevel 1 goto :VERSION_FILE_FAILED
>> "%VERSION_SOURCE%" echo [assembly: AssemblyFileVersion^("%APP_VERSION%.0"^)]
if errorlevel 1 goto :VERSION_FILE_FAILED

echo ===================================================
echo  AhBi_WimToolkit v%APP_VERSION% Windows Build
echo ===================================================
echo Compiler: %CSC_PATH%
echo Source:   %SRC_FILE%
echo Output:   %OUT_EXE%
echo.

if exist "app.ico" goto :BUILD_WITH_ICON

:BUILD_WITHOUT_ICON
"%CSC_PATH%" /nologo /optimize+ /platform:anycpu /codepage:65001 /target:winexe /out:"%OUT_EXE%" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll "%SRC_FILE%" "%VERSION_SOURCE%"
if errorlevel 1 goto :BUILD_FAILED
goto :BUILD_SUCCEEDED

:BUILD_WITH_ICON
"%CSC_PATH%" /nologo /optimize+ /platform:anycpu /codepage:65001 /target:winexe /win32icon:app.ico /out:"%OUT_EXE%" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll "%SRC_FILE%" "%VERSION_SOURCE%"
if errorlevel 1 goto :BUILD_WITHOUT_ICON

:BUILD_SUCCEEDED
if not exist "%OUT_EXE%" goto :BUILD_FAILED
echo.
echo Build completed: %OUT_EXE%
if /i not "%CI%" == "true" if /i not "%CI%" == "1" start "" "%OUTPUT_DIR%"
goto :END

:NO_PATCH_VERSION
echo ERROR: No semantic version heading was found in %PATCH_NOTES%.
set "EXIT_CODE=1"
goto :END

:VERSION_FILE_FAILED
echo ERROR: Could not generate assembly version metadata from %PATCH_NOTES%.
set "EXIT_CODE=1"
goto :END

:NO_SOURCE
echo ERROR: Source file %SRC_FILE% was not found.
set "EXIT_CODE=1"
goto :END

:NO_PATCH_NOTES
echo ERROR: Patch notes file %PATCH_NOTES% was not found.
set "EXIT_CODE=1"
goto :END

:NO_WIMLIB
echo ERROR: Required wimlib runtime, license, or source files are missing.
set "EXIT_CODE=1"
goto :END

:NO_CSC
echo ERROR: The .NET Framework C# compiler (csc.exe) was not found.
set "EXIT_CODE=1"
goto :END

:BUILD_FAILED
echo ERROR: Build failed. Review the compiler output above.
set "EXIT_CODE=1"
goto :END

:END
if /i not "%~1" == "--no-pause" pause
exit /b %EXIT_CODE%
