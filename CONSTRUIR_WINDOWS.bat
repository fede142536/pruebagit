@echo off
chcp 65001 >nul
setlocal
rem Genera el juego para Windows (notebook) sin abrir Unity: deja Builds\POTRERO_Windows.zip para copiarlo a la otra computadora.
rem Antes: corre ACTUALIZAR_JUEGO.bat. IMPORTANTE: cierra Unity (no puede haber dos copias abiertas del mismo proyecto).

set "PROJ=%USERPROFILE%\Juego de futbol"
set "ANS="
echo.
echo ==================================================================
echo   Construir el juego para Windows (notebook)
echo ==================================================================
echo   Carpeta del proyecto: "%PROJ%"
set /p "ANS=  Pulsa Enter para usarla o escribe otra ruta: "
if defined ANS set "PROJ=%ANS%"
set "PROJ=%PROJ:"=%"
if not exist "%PROJ%\Assets\" goto noproject

rem Busca el Unity instalado por Unity Hub (la version mas nueva).
set "UNITY="
for /f "delims=" %%D in ('dir /b /ad /o:n "%ProgramFiles%\Unity\Hub\Editor" 2^>nul') do (
  if exist "%ProgramFiles%\Unity\Hub\Editor\%%D\Editor\Unity.exe" set "UNITY=%ProgramFiles%\Unity\Hub\Editor\%%D\Editor\Unity.exe"
)
if not defined UNITY goto nounity

rem Unity no puede abrir en segundo plano un proyecto que ya esta abierto en el editor: sale con codigo 1 sin decir nada.
tasklist /FI "IMAGENAME eq Unity.exe" 2>nul | find /I "Unity.exe" >nul
if not errorlevel 1 goto unityopen

echo.
echo   Unity: "%UNITY%"
echo   Construyendo (la primera vez tarda varios minutos: cambia la plataforma a Windows)...
if not exist "%PROJ%\Builds" mkdir "%PROJ%\Builds"
if exist "%PROJ%\Builds\POTRERO_Windows.zip" del /f /q "%PROJ%\Builds\POTRERO_Windows.zip"
"%UNITY%" -batchmode -nographics -quit -projectPath "%PROJ%" -buildTarget Win64 -executeMethod Football.Game.Editor.BuildWindows.BuildBatch -logFile "%PROJ%\Builds\build_windows.log"
set "CODE=%ERRORLEVEL%"
if not "%CODE%"=="0" goto failed
if not exist "%PROJ%\Builds\POTRERO_Windows.zip" goto failed

echo.
echo   LISTO: "%PROJ%\Builds\POTRERO_Windows.zip"
echo   Copialo a la notebook (pendrive o red), descomprimelo alla y abre POTRERO.exe.
echo   Pasos y teclas: Docs\COMO_PROBAR_EN_WINDOWS.md
explorer "%PROJ%\Builds"
goto end

:failed
echo.
echo   FALLO la construccion (codigo %CODE%). Archivo completo: "%PROJ%\Builds\build_windows.log"
echo   Si el editor de Unity esta abierto con este proyecto, cierralo y vuelve a probar.
echo.
echo   ---- ultimas lineas del registro (mandamelas) ----
powershell -NoProfile -Command "if (Test-Path -LiteralPath '%PROJ%\Builds\build_windows.log') { Get-Content -LiteralPath '%PROJ%\Builds\build_windows.log' -Tail 40 }"
echo   --------------------------------------------------
goto end
:unityopen
echo.
echo   Unity esta abierto (Unity.exe en ejecucion). Cierra el editor de Unity, espera unos segundos y vuelve a correr este archivo:
echo   no se puede construir en segundo plano un proyecto que esta abierto.
goto end
:nounity
echo.
echo   No encontre Unity en "%ProgramFiles%\Unity\Hub\Editor". Abre Unity y usa el menu Football ^> Construir juego para Windows (notebook).
goto end
:noproject
echo.
echo   No encuentro un proyecto de Unity en "%PROJ%".
:end
echo.
pause
