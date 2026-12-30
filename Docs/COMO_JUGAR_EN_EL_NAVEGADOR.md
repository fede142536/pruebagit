# Cómo jugar en el navegador del celular

El juego completo en una sola página: no hay que instalar nada ni tener la computadora cerca.

1. Abrí el enlace de la página en **Chrome**, con la misma cuenta de Claude con la que se publicó.
2. Esperá a que termine de cargar (pesa unos 14 MB: la primera vez, mejor con wifi) y tocá **TOCÁ PARA JUGAR**.
3. Poné el teléfono de costado. Si tenés bloqueado el giro, el juego se acomoda solo.

**Si te interrumpen en un partido.** Queda en pausa y guardado. Si el teléfono cierra la página, al volver te avisa y seguís desde el mismo segundo. Vale para el último partido y en ese mismo teléfono; si en el medio el juego se actualizó, ese partido se juega de nuevo.

**Los ajustes de los partidos de tu carrera** (dificultad, minutos y velocidad) se cambian cuando quieras, en OFICINA → Ajustes de los partidos o con el botón AJUSTES de «Antes del partido». Valen desde el próximo partido.

**Si salís campeón** en la carrera o en el torneo jugando vos el partido, hay fiesta en la cancha: la copa, la vuelta olímpica y la foto. Dura medio minuto y se salta con un toque.

**Dónde queda la partida.** En el navegador y en tu cuenta de Claude, sola, cada vez que el juego guarda. La copia en la cuenta tarda unos segundos: no cierres la página justo después de un partido importante. Las carreras de la app de Android o de Windows son otras: no se mezclan con estas.

**Las actualizaciones no borran la partida.** Solo se pierde si borrás los datos del navegador y además no hay copia en tu cuenta. Para quedarte tranquilo, en la pantalla de entrada hay dos botones:

- **DESCARGAR PROGRESO** guarda un archivo `potrero-AAAA-MM-DD.json` con tus carreras, el torneo, las camisetas, las marcas y los ajustes. Desde la app de Claude puede no funcionar: abrí la página en Chrome.
- **SUBIR PROGRESO** lo vuelve a cargar, en este teléfono o en otro. Si ya hay una partida, avisa la fecha de la copia y pide confirmar antes de reemplazarla. Un archivo dañado o de otra cosa no cambia nada.

**Si va lento.** Ajustes → «Calidad gráfica» → BAJA (los jugadores pasan a un cuerpo más simple: el real se ve desde MEDIA). También ayuda cerrar otras pestañas.

**Qué no trae.** Tus escudos y fotos de camisetas y la importación de Excel.

**Los cánticos.** Suenan los temas del repositorio: con Boca de local, casi siempre los de La 12; con los demás, el repertorio general. Se bajan de a uno durante el partido (menos de 1,5 MB cada uno). Sin internet cantan tres cantos propios del juego.

**La música de los menús.** Suenan las siete canciones del repositorio, una tras otra, empezando por una al azar: Latin Loop Brasil, Magalenha y las cinco de Baila Nova. Se bajan de a una (entre 1,5 y 4 MB) y se eligen en **Ajustes → Audio**. Sin internet suena Latin Loop, que se baja al abrir la página.

**Para descargarlo y jugarlo sin internet** usá `potrero-completo.html` (lo arma `Tools/build-web.sh` junto a la página): es un solo archivo, de unos 50 MB, con los cantos y la música adentro. Si en cambio descargás la página normal, suena una hinchada sintética y los menús quedan mudos, porque el audio queda afuera. Abrilo con Chrome. La partida de este archivo es independiente de la de la página: se pasa con DESCARGAR PROGRESO y SUBIR PROGRESO.

**Privada.** La página tiene nombres reales de jugadores y grabaciones de terceros, y es para uso personal: no la compartas.

## Volver a armarla (para quien desarrolla)

`Tools/build-web.sh` deja `Builds/potrero.html`, los temas en `Builds/cantos/`, las canciones de los menús en `Builds/musica/` y los sonidos e imágenes que pesan en `Builds/recursos/` (se publican juntos, con esas mismas carpetas); `Tools/build-web.sh --probar` la juega sola y avisa si algo falla, y `--arm` la corre en un procesador de 32 bits emulado, como el del Galaxy A13. Las demás opciones están al principio del script. Detalle técnico: D-215 en `DECISIONS.md`.
