# Click por color

Programa para Windows que vigila un recuadro de la pantalla y hace clic mientras aparece en él
el color que tú elijas. Cuando el color desaparece, deja de hacer clic.

## Usarlo

Descarga [`Click.exe`](Click.exe) y ábrelo. No hay que instalar nada (Windows 10 u 11).
Como no lleva firma digital, la primera vez Windows puede avisar: **Más información → Ejecutar de todas formas**.

1. **Elegir zona**: arrastra un recuadro sobre lo que quieres vigilar.
2. **Cuentagotas**: espera a que aparezca el color (por ejemplo, el amarillo), pulsa el botón y haz clic sobre él.
3. **Marcar punto**: haz clic donde el programa tiene que pulsar.
4. Pon cada cuántos milisegundos quieres un clic (1000 = uno por segundo).
5. Pulsa **Iniciar** o **F6**.

| Para… | Haz esto |
|---|---|
| Iniciar o pausar | **F6** |
| Parar de emergencia | **F8**, o empuja el ratón hasta la esquina superior izquierda |
| Hacer clic solo cuando tú quieras | Elige *Con permiso* y mantén pulsada **F7** |

Las teclas se pueden cambiar. Los ajustes se guardan solos, por perfiles, en `%APPDATA%\Click\perfiles.xml`.

## Si algo no va

- **No detecta el color**: mira «Color detectado». Si se queda cerca del mínimo, sube la tolerancia,
  baja el mínimo o elige una zona más ajustada.
- **Se para al poner el ratón encima**: el botón cambia de tono. Añade también ese segundo color.
- **La ventana se mueve**: activa «La zona sigue a la ventana del programa». Sigue la posición, no los cambios de tamaño.
- **No hace clic en un programa abierto como administrador**: abre Click también como administrador.
- **La zona sale en negro**: algunos juegos a pantalla completa no se dejan leer. Ponlos en ventana o en ventana sin bordes.
- La zona se lee tal como se ve: si otra ventana la tapa, el programa ve esa otra ventana.
- Algunos juegos prohíben los autoclickers y pueden sancionar la cuenta. Click no intenta ocultarse.

## Compilarlo

Hace falta el SDK de .NET 10. Funciona también desde Linux.

```bash
dotnet build src/Click -c Release -f net48
```

El resultado queda en `src/Click/bin/Release/net48/Click.exe`. Las pruebas de la lógica:

```bash
dotnet test tests/Click.Tests
```
