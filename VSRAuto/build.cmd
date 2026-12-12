@echo off
setlocal
rem Build VSRAuto roi chep ra bin\Release\VSRAuto: VSRAuto.exe va VSRAuto-ChayNgam.exe
cd /d "%~dp0"
set "DEST=%~dp0bin\Release\VSRAuto"
set "OUT=%~dp0..\buildcheck-auto-publish"
set "TMPBIN=%~dp0..\buildcheck-autopub-bin"

call :checkrunning
if errorlevel 1 goto :fail

if exist "%OUT%" rmdir /s /q "%OUT%"
echo Dang build, cho mot chut...
dotnet publish VSRAuto.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none "-p:BaseOutputPath=%TMPBIN%/" -o "%OUT%"
if errorlevel 1 goto :fail

rem Kiem tra lai: co the app vua duoc mo trong luc build
call :checkrunning
if errorlevel 1 goto :fail

if not exist "%DEST%" mkdir "%DEST%"
copy /y "%OUT%\VSRAuto.exe" "%DEST%\VSRAuto.exe" >nul || goto :fail
copy /y "%OUT%\VSRAuto.exe" "%DEST%\VSRAuto-ChayNgam.exe" >nul || goto :fail
copy /y "%OUT%\ioc_fields_config.json" "%DEST%\" >nul || goto :fail
rem Account.json da co thi giu nguyen, khong ghi de
if not exist "%DEST%\Account.json" copy "%OUT%\Account.json" "%DEST%\" >nul

rmdir /s /q "%OUT%"
rmdir /s /q "%TMPBIN%"
echo.
echo XONG. Hai file exe nam o: %DEST%
pause
exit /b 0

:checkrunning
for %%P in (VSRAuto.exe VSRAuto-ChayNgam.exe) do (
    tasklist /fi "imagename eq %%P" | "%SystemRoot%\System32\find.exe" /i "%%P" >nul && (
        echo %%P dang chay. Hay dong lai roi chay lai file nay.
        exit /b 1
    )
)
exit /b 0

:fail
echo.
echo LOI: chua cap nhat duoc file exe. Xem thong bao o tren.
pause
exit /b 1
