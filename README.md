# Simulación de Física: Energía Cinética (LabVR FIME)

Simulación en realidad virtual de energía cinética, potencial y térmica en una rampa, con prácticas guiadas y quiz.
Proyecto Unity **2022.3.62f3** con **OpenXR** y XR Interaction Toolkit 2.6.4.

> 📘 Guía completa (Oasis/SteamVR, Quest, configuración manual de Unity, problemas conocidos): [docs/GUIA-VR.md](docs/GUIA-VR.md)

## Versiones

| Versión | Qué es |
|---|---|
| **v1.0.0** | Primera versión estable: unifica las dos anteriores, OpenXR (Quest 2/3/3S, Acer WMR con SteamVR + Oasis, teclado y mouse) |
| v0.2.0 | Versión de servicio social (ago–dic 2026), trabajada fuera del repo a partir de `c673b60`. Rama `version-0.2-servicio-social` |
| v0.1.0 | Versión del laboratorio (ene–may 2025), commit `3772e42` de `Emmanuel_test` |

Las versiones 0.x se conservan como historial (pre-releases, solo código).

## Plataformas

| Build | Archivo | Visores / uso |
|---|---|---|
| Android (standalone) | `EnergiaCinetica.apk` | Meta Quest 2, 3 y 3S sin PC |
| Windows | `EnergiaCinetica.exe` | VR en PC por OpenXR: Acer WMR (SteamVR + Oasis), Quest con Link / Air Link / Steam Link. Sin visor: modo teclado y mouse |

Los builds de cada versión están en **Releases**.

### Windows: modos de inicio

- `EnergiaCinetica.exe`: automático. Usa VR si encuentra un visor; si no, entra en modo teclado.
- `Iniciar - Teclado y mouse.bat`: fuerza el modo escritorio (argumento `-teclado`).
- `Iniciar - VR (SteamVR o Meta Link).bat`: fuerza VR (argumento `-vr`).

Para VR en la PC, abre **SteamVR** (Acer con Oasis) o **Meta Quest Link** antes de iniciar el `.exe`, y deja ese programa como runtime OpenXR activo.

### Controles del modo escritorio

| Tecla | Acción |
|---|---|
| WASD / flechas | Mover (Shift para correr) |
| Clic derecho + mouse | Mirar |
| Clic izquierdo | Botones, sliders, agarrar (mantener presionado) |
| Rueda | Acercar o alejar el objeto agarrado |
| R | Reiniciar el patinador |
| H | Mostrar u ocultar la ayuda |

### Instalar el APK en un Quest

1. Activa el modo desarrollador en el visor (app Meta Horizon → Dispositivo → Modo desarrollador).
2. Conecta el visor por USB y acepta la depuración USB dentro del visor.
3. Ejecuta `adb install -r EnergiaCinetica.apk`.
4. En el visor, abre *Biblioteca → Fuentes desconocidas → Energia Cinetica*.

## Desarrollo

Abre el proyecto con Unity Hub, usando Unity **2022.3.62f3** con los módulos *Android Build Support* y *Windows Build Support (Mono)*.

Menú **LabVR** del editor:

- `LabVR/0. Migrar escenas (integración)`: XR Origin en Floor, física nueva del patinador y quiz con retroalimentación en las escenas.
- `LabVR/1. Configurar OpenXR y Player Settings`: loaders, perfiles de control, dispositivos Quest y Player Settings.
- `LabVR/2. Build Android (Quest APK)`: genera `Builds/Android/EnergiaCinetica.apk`.
- `LabVR/3. Build Windows (VR + teclado)`: genera `Builds/Windows/`.

Desde la terminal (en macOS el ejecutable es `.../Unity.app/Contents/MacOS/Unity`):

```bash
Unity -batchmode -quit -projectPath . -executeMethod ProjectSetup.ConfigureAll
Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod ProjectSetup.BuildAndroid
Unity -batchmode -quit -projectPath . -buildTarget Win64   -executeMethod ProjectSetup.BuildWindows
```

Las nuevas funciones y correcciones se hacen en ramas a partir de `main` y entran por Pull Request.

### Estructura relevante

- `Assets/Scenes/1 UI Inicio.unity`: menú de inicio.
- `Assets/Scenes/2 Fisica Simulacion.unity`: aula con la rampa, Práctica 1 y 2.
- `Assets/Components/Scripts/`: simulación (`change_mass_script`, `PieChart`, `SkaterVRController`), quiz (`GameManager`, `QuizFeedback`).
- `Assets/Components/Scripts/Platform/`: arranque VR o escritorio (`PlatformModeBootstrap`) y controles de teclado (`DesktopModeController`).
- `Assets/Editor/ProjectSetup/`: configuración reproducible, migración de escenas y builds.
