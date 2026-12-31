# Datos del plantel inicial

Fuente de las fechas de nacimiento, los perfiles de pierna y las tasaciones de Transfermarkt — [Football Data from Transfermarkt, de David Cariboo](https://www.kaggle.com/datasets/davidcariboo/player-scores), archivos `players.csv` y `player_valuations.csv`.

Se cruzaron los planteles de Argentina, las ligas y los equipos continentales por nombre completo sin tildes ni signos, nacionalidad y línea de juego. Se descartaron nombres duplicados, fichas sin fecha de nacimiento, registros cuya última temporada fuera anterior a 2022 y edades fuera del intervalo de 16 a 46 años en 2026. El cruce automático puede omitir futbolistas o confundir homónimos.

En `Game/Assets/Football/Resources/player_refs.json` cada nombre del juego apunta a cinco campos separados por barras verticales. Son la fecha de nacimiento, la pierna hábil, la fecha de la última tasación disponible desde enero de 2025, el importe en euros y el identificador de Transfermarkt. El importe cero indica que no hay una tasación para mostrar.

Hay 2.177 fechas de nacimiento y 1.909 tasaciones históricas, con datos hasta junio de 2026. El juego funciona sin conexión. Las nuevas carreras usan la fecha de nacimiento para calcular la edad y las partidas previas conservan sus fechas guardadas. Fuera de la carrera se usa la edad que cumple el jugador durante 2026. Si faltan datos de nacimiento o pierna hábil se conserva la estimación del juego.

La ficha muestra la referencia en euros junto a su fecha. El precio para negociar en la partida sigue dependiendo de la economía y de la evolución del jugador.
