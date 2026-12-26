# AthleteBuilder

Arma el cuerpo de los jugadores que se usa en calidad MEDIA o más: `Game/Assets/Football/Resources/Athlete/athlete.bytes` (mallas) y `detail.jpg`
(pliegues, costuras, caras y pelo). Todo sale de la malla humana de MakeHuman, que es de dominio público (CC0 1.0), y de la ropa que se simula acá. Decisión D-222.

```
git clone https://github.com/makehumancommunity/makehuman
pip install bpy numpy scipy pillow                                    # Python 3.13; bpy es Blender como biblioteca
MAKEHUMAN=makehuman Tools/AthleteBuilder/construir.sh                 # todo, unos minutos
MAKEHUMAN=makehuman Tools/AthleteBuilder/construir.sh --sin-tela      # sin volver a simular la ropa
python3 Tools/mixamo/import_animations.py                             # solo si cambiaron las articulaciones: las animaciones se adaptan a este esqueleto
dotnet run -c Release --project Tools/SkinCheck -- --athlete Game/Assets/Football/Resources/Athlete/athlete.bytes
```

## Qué hace cada paso

| Archivo | Qué hace |
|---|---|
| `mh.py`, `pose.py` | Leen la malla y sus formas, la ponen con contextura de futbolista (1,83 m) y la llevan a la pose de reposo del juego. De ahí salen las 20 articulaciones |
| `tela.c`, `tela.py` | Simulador de tela propio (posiciones con subpasos): la tela casi no estira, se arruga y choca con el cuerpo |
| `prendas.py`, `vestir.py` | Cortan la camiseta y el pantalón sobre el cuerpo con los brazos abiertos, y los dejan caer mientras baja los brazos |
| `piezas.py` | Medias con canillera, botines con cordones y tapones, guantes de arquero y la piel que queda a la vista |
| `alta.py`, `empaque.py` | Juntan todo en una malla fina, marcan paños y costuras y reparten la textura |
| `baja.py`, `pesos.py` | Mallas livianas de cerca, de media distancia y de lejos, pesos de los huesos y relieve de los pliegues |
| `traje.py` | Ropa de los DT: saco con solapas, camisa, corbata, botones y bolsillos, campera deportiva y pantalón con franja (D-223). Las piezas chicas se apoyan sobre la prenda y toman sus huesos |
| `caras.py`, `cabeza.py`, `pelo.py` | Dieciocho caras inventadas (no son de nadie), sus cejas, barba y nacimiento del pelo, y el dibujo del pelo lacio y con rulos |
| `exporta.py` | Reparte hombros y caderas con sus huesos auxiliares y escribe los dos archivos del juego |

## Qué tocar

- Contextura: `KW` y `LEGS` en `ropa.py`. Alto: `HEIGHT` en `pose.py`.
- Corte de la ropa: `hem`, `flare`, `cuff` y `ease` en `vestir.py`.
- Traje: altura del botón, del cuello y abertura de las solapas, al principio de `traje.py`.
- Triángulos por pieza (cerca, media distancia, lejos): `TARGET` en `baja.py`. El límite por jugador lo controla SkinCheck.
- Dónde se dobla la tela: `ARMHOLE` (axila), `HANG` (ruedo y muslos), `FOLD` (codo y rodilla) y `KNEE` (anillos de la rodilla) en `baja.py`.
- Otras caras: otra semilla en `caras.py` (`python3 caras.py 12` dentro de `trabajo/`).

Cada punto lo mueven dos huesos. Entre el tronco y un brazo o un muslo pasa por un hueso auxiliar que gira la mitad (`SkinnedBodyGeometry.HalfTurnBones`): sin él, el hombro se
estrangulaba al levantar el brazo.

El formato de `athlete.bytes` está documentado en `AthleteBody.Parse`. El relieve se guarda respecto de la malla liviana y con los ejes de la textura; esa misma cuenta está en
`FootballPlayer.shader` y en `Web/gl.js`: si se cambia en un lugar, hay que cambiarla en los tres.
