# Click por color

Programa para Windows que vigila todas las zonas de la pantalla que quieras, cada una con sus propios colores,
y hace clic mientras aparecen. Cuando el color desaparece, deja de hacer clic.

## Usarlo

Descarga [`Click.exe`](Click.exe) y ábrelo. No hay que instalar nada (Windows 10 u 11).
Como no lleva firma digital, la primera vez Windows puede avisar: **Más información → Ejecutar de todas formas**.

1. **Añadir zona**: arrastra un recuadro sobre lo que quieres vigilar. Repítelo para tener tantas como quieras.
2. Elige una zona en la lista y dile qué busca. **Añadir color**: espera a que aparezca (por ejemplo, el amarillo),
   pulsa el botón y haz clic sobre él. Cada zona tiene sus colores, su tolerancia y su mínimo, y puede llevar varios colores.
3. **Marcar punto**: haz clic donde el programa tiene que pulsar para esa zona.
   Después de cada clic el ratón vuelve a donde lo tenías; se puede desactivar.
   Al terminar los clics, también vuelve a ponerse delante la ventana que estabas usando; se puede desactivar.
   Mientras muevas el ratón o tengas un botón pulsado, Click espera: actúa cuando lleva medio segundo quieto.
   Si tocas el teclado, espera a que lleves 4 segundos sin escribir (solo mira cuándo, no qué tecla).
   Los dos tiempos se cambian en «Esperar sin tocar ratón… teclado» (0 = no esperar).
4. Pon cada cuántos milisegundos quieres un clic (1000 = uno por segundo).
5. Pulsa **Iniciar** o **F6**. Cada zona queda rodeada por un marco mientras Click está en marcha; al pararlo, desaparece.

## Mover las zonas con el ratón

Mantén pulsado **Ctrl** y aparecen los recuadros en naranja:

- **Arrastra** un recuadro para llevarlo a otro sitio. Si su punto de clic está dentro, va con él; si está fuera, se queda.
- **Doble clic** en un recuadro para que esa zona busque el color que hay justo donde pulsas. Sustituye a los que tenía.

Mientras tanto no se hace ningún clic. Con Click parado funciona igual, pero con su ventana delante, para que los recuadros
no aparezcan cada vez que uses Ctrl en otro programa. En «Mover zonas» puedes cambiar la tecla o poner «Ninguna»,
por ejemplo si en tu juego usas Ctrl.

## Desactivar una zona sin quitarla

Mantén pulsado **Mayús** y haz **clic** en un recuadro: se queda en su sitio, en gris, y Click no hace caso de su color.
Otro clic igual la vuelve a activar. También se puede con la casilla **Activada** de cada zona, y la tecla se cambia en
«Desactivar». Las zonas desactivadas siguen así al cerrar y abrir el programa.

## Volver a tu ventana

Un clic en otro programa lo pone delante y te quita la ventana en la que estabas. Cuando ya no queda ningún color que
pulsar, Click te la devuelve, para que sigas escribiendo donde lo dejaste. Si a mitad de los clics tocas el teclado o
mueves el ratón, te la devuelve en ese momento. Si entre medias eliges tú otra ventana, se queda la que has elegido.
Con más de segundo y medio entre clic y clic, la devuelve también entre uno y otro.

## Trabajar en una ventana tapada, sin usar tu ratón

En **Ventana** (apartado 1) elige el programa donde están los colores. Desde ese momento Click trabaja solo dentro de él:

- Lee los colores aunque otra ventana lo tape y hace los clics sin mover tu ratón ni quitarte la ventana que usas.
- Los recuadros quedan pegados a esa ventana: lo que la tape los tapa también.
- Al añadir una zona, un color o un punto se ve esa ventana entera, aunque esté tapada, y solo se puede marcar en ella.
- No espera a que dejes el ratón o el teclado, y la esquina de emergencia no actúa: para parar, **F6** o **F8**.

Tiene que estar **abierta, no minimizada**: minimizada no se dibuja y no hay color que leer.

**Probar** manda un solo clic a la zona elegida. Si no hace nada, ese programa no acepta clics en segundo plano (muchos juegos
leen el ratón directamente): vuelve a «Toda la pantalla». Los navegadores pueden dejar de dibujar cuando quedan tapados del
todo: si el color no cambia, deja a la vista un trozo de su ventana.

Las zonas que ya tenías en ese programa valen igual. Las de otros programas se avisan, para que les cambies el sitio o las desactives.

## Prioridad entre las zonas

Manda la de más arriba en la lista. Si varias tienen su color a la vez, se pulsa solo la primera; las demás esperan
a que lo pierda. Se decide de nuevo en cada lectura, así que si una zona de más arriba recupera su color, vuelve a ella
enseguida. El orden se cambia con **Subir** y **Bajar**.

Si una zona no se puede leer (su programa está minimizado, por ejemplo), cuenta como «sin color» y la ventana lo avisa.
Todas comparten el ritmo, el modo y las teclas. Al actualizar desde una versión con dos zonas, las dos conservan
los colores que tenían.

## Teclas

| Para… | Haz esto |
|---|---|
| Iniciar o pausar | **F6** |
| Parar de emergencia | **F8**, o empuja el ratón hasta la esquina superior izquierda |
| Hacer clic solo cuando tú quieras | Elige *Con permiso* y mantén pulsada **F7** |

Las teclas se pueden cambiar. Los ajustes se guardan solos, por perfiles, en `%APPDATA%\Click\perfiles.xml`.

## Actualizaciones

Click mira en GitHub al abrirse y cada media hora. Cuando hay una versión nueva, el botón de arriba a la derecha
pasa a **Actualizar a …**: al pulsarlo, la descarga, comprueba que ha llegado bien, se cierra y se vuelve a abrir ya
actualizado, con tus ajustes. Si algo falla, se queda la versión que tenías. El repositorio tiene que ser público.

## Si algo no va

- **No detecta el color**: mira «Color detectado». Si se queda cerca del mínimo, sube la tolerancia,
  baja el mínimo o elige una zona más ajustada.
- **Se para al poner el ratón encima**: el botón cambia de tono. Añade también ese segundo color.
- **Se pone verde y no pasa nada**: la barra verde dice que ve el color; el marco verde en la pantalla, que está haciendo
  clic. Con el marco verde y sin efecto, el otro programa no recoge el clic: prueba con un clic cada 250 ms, revisa el
  punto y desactiva «Devolver el ratón a su sitio después de cada clic». Si no, abre Click como administrador.
- **La ventana se mueve**: activa «Cada zona sigue a la ventana de su programa». Sigue la posición, no los cambios de tamaño.
- **No hace clic en un programa abierto como administrador**: abre Click también como administrador.
- **La zona sale en negro**: algunos juegos a pantalla completa no se dejan leer. Ponlos en ventana o en ventana sin bordes.
- Con «Toda la pantalla», la zona se lee tal como se ve: si otra ventana la tapa, el programa ve esa otra ventana.
- **Una ventana elegida sale en negro o no recoge los clics**: su programa no admite el segundo plano. Usa «Toda la pantalla».
- Algunos juegos prohíben los autoclickers y pueden sancionar la cuenta. Click no intenta ocultarse.

## Publicar una versión nueva

1. Sube el número de `<Version>` en `src/Click/Click.csproj`.
2. Ejecuta `./publicar.sh`: pasa las pruebas, compila `Click.exe` y escribe `version.txt`.
3. Haz commit y push a la rama principal. Los programas instalados la detectan solos.

## Compilarlo

Hace falta el SDK de .NET 10. Funciona también desde Linux.

```bash
dotnet build src/Click -c Release -f net48
```

El resultado queda en `src/Click/bin/Release/net48/Click.exe`. Las pruebas de la lógica:

```bash
dotnet test tests/Click.Tests
```
