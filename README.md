# Click por color

Programa para Windows que vigila una o dos zonas de la pantalla y hace clic mientras aparece en ellas
el color que tú elijas. Cuando el color desaparece, deja de hacer clic.

## Usarlo

Descarga [`Click.exe`](Click.exe) y ábrelo. No hay que instalar nada (Windows 10 u 11).
Como no lleva firma digital, la primera vez Windows puede avisar: **Más información → Ejecutar de todas formas**.

1. **Elegir zona 1**: arrastra un recuadro sobre lo que quieres vigilar. **Elegir zona 2** es opcional.
2. **Cuentagotas**: espera a que aparezca el color (por ejemplo, el amarillo), pulsa el botón y haz clic sobre él.
3. **Punto 1** y **Punto 2**: haz clic donde el programa tiene que pulsar para cada zona.
   Después de cada clic el ratón vuelve a donde lo tenías; se puede desactivar.
   Mientras muevas el ratón o tengas un botón pulsado, Click espera: actúa cuando lleva medio segundo quieto.
   Si tocas el teclado, espera a que lleves 4 segundos sin escribir (solo mira cuándo, no qué tecla).
   Los dos tiempos se cambian en «Esperar sin tocar ratón… teclado» (0 = no esperar).
4. Pon cada cuántos milisegundos quieres un clic (1000 = uno por segundo).
5. Pulsa **Iniciar** o **F6**. Cada zona queda rodeada por un marco mientras Click está en marcha; al pararlo, desaparece.

## Prioridad entre las dos zonas

La zona 1 manda siempre. Se decide de nuevo en cada lectura, unas 50 veces por segundo:

| Zona 1 | Zona 2 | Hace clic en |
|---|---|---|
| con color | con color | zona 1 |
| con color | sin color | zona 1 |
| sin color | con color | zona 2 |
| sin color | sin color | ninguna |

Si la zona 1 recupera el color mientras se pulsa la 2, vuelve a la 1 enseguida. Si la zona 1 no se puede leer
(su programa está minimizado, por ejemplo), cuenta como «sin color» y la ventana lo avisa.
Las dos zonas comparten colores, tolerancia, ritmo, modo y teclas.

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
- La zona se lee tal como se ve: si otra ventana la tapa, el programa ve esa otra ventana.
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
