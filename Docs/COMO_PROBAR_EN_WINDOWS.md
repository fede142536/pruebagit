# Cómo probar POTRERO en la notebook (Windows)

Equipo de destino: **Windows 10 Pro 22H2, 64 bits · Intel Core i5-3210M 2,5 GHz (2 núcleos) · 8 GB de RAM · Intel HD Graphics 4000 · SSD de 932 GB · sin pantalla táctil**.
Es un equipo modesto (de 2012): el juego lo trata como el celular de gama baja. Con la **calidad baja** y la calidad automática debería moverse; no está medido (ver «Qué esperar»).

## 1. Armar el juego (en la PC donde está Unity)
1. Actualizá el proyecto con `ACTUALIZAR_JUEGO.bat`, como siempre.
2. **Opción A (sin abrir Unity):** cerrá Unity y ejecutá `CONSTRUIR_WINDOWS.bat`. Cambia la plataforma a Windows solo (la primera vez tarda varios minutos).
   **Opción B (desde Unity):** `File > Build Profiles`, elegí **Windows**, `Switch Platform`; después el menú **Football > Construir juego para Windows (notebook)**.
3. Al terminar queda **`Builds\POTRERO_Windows.zip`** (y la carpeta `Builds\Windows\` con `POTRERO.exe`). Si falla, mandame las últimas líneas de `Builds\build_windows.log`.
4. Cuando quieras volver a compilar el APK, cambiá la plataforma de nuevo a Android (o usá `CONSTRUIR_APK.bat`, que la cambia solo).

## 2. Instalarlo en la notebook
1. Copiá `POTRERO_Windows.zip` con un pendrive o por red y **descomprimí toda la carpeta** (clic derecho > Extraer todo). No lo abras desde dentro del `.zip`.
2. Abrí **`POTRERO.exe`**. Si aparece «Windows protegió tu PC»: **Más información > Ejecutar de todas formas** (es un juego personal sin firma digital).
3. No hace falta instalar nada: el juego usa DirectX 11, que ya trae Windows 10 y que tu HD Graphics 4000 soporta.

## 3. Teclas (se pueden cambiar en Ajustes > Controles)
| Acción | Tecla | Acción | Tecla |
|---|---|---|---|
| Mover | W A S D | Barrida | Q |
| Esprintar | Mayús izq. (mantener) | Presionar | E (mantener) |
| Pase | J (tocar: automático; mantener: potencia) | Segunda marca | F (mantener) |
| Tiro | K (mantener y soltar) | Cambiar jugador | Tab |
| Pase filtrado | L | Arquero | G |
| Centro | I | Pausa | Esc |
| Despejar | R | **Pantalla completa / ventana** | **F11** |

El mouse sirve para los menús (clic = toque). También funciona un mando de Xbox. Los botones táctiles en pantalla vienen **apagados** en la PC (queda solo el de pausa); se vuelven a mostrar en Ajustes > Controles > «Botones en pantalla». Para escribir el nombre del DT se usa el teclado.

## 4. Qué esperar y cómo ajustar
- **Primera vez:** el juego detecta los gráficos integrados de Intel y arranca en **calidad media** (D-166; antes era baja). En Ajustes > Gráficos hay un cuarto perfil, **PC**: resolución completa, suavizado 4x, filtrado anisotrópico 16x y jugadores con el detalle completo hasta el doble de lejos. El cuerpo real de los jugadores se ve desde MEDIA (D-222). Si en tu notebook no se mueve bien, bajá a MEDIA o BAJA. La ventana es de 1280 × 720; F11 pasa a pantalla completa.
- **«Calidad automática: Sí»** (viene encendida) baja la resolución de render, el suavizado, las sombras y el público si los FPS no alcanzan, y aprende para el próximo partido.
- **Panel de depuración** (Ajustes > Gráficos > «Panel de depuración: Sí»): muestra FPS, tiempo por fotograma y la carga del estadio y del público. **Mandame una captura** de un partido de 11 contra 11 para calibrar.
- **Sin medir todavía:** el procesador (2 núcleos) puede ser el límite, no solo la placa de video. Si va a menos de 25 FPS en calidad baja, decímelo con la captura del panel y buscamos qué recortar.

## 5. Si algo falla
- **Pantalla negra o cierre al abrir:** actualizá el controlador de video de Intel (Windows Update o intel.com > Asistente de controladores) y probá de nuevo.
- **Registro de errores:** `%USERPROFILE%\AppData\LocalLow\Personal\Football Game\Player.log` (pegá ese archivo o sus últimas líneas).
- **Guardado de la carrera y ajustes:** quedan en la notebook (registro de Windows y `AppData\LocalLow\Personal\Football Game`); no se comparten con el celular.
- **Salir:** Esc en el menú principal o Alt+F4.
