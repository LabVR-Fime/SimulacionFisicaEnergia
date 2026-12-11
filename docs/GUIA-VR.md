# Guía de VR: Energía Cinética

Esta guía documenta la migración del proyecto a **OpenXR** y la configuración necesaria para correrlo en:

- **Meta Quest 2, 3 y 3S**, como APK standalone o desde la PC con Link.
- **Acer Windows Mixed Reality (WMR)**, con **SteamVR + Oasis**.
- **PC sin visor**, en modo teclado y mouse.

Explica qué hay que instalar y configurar en cada equipo, cómo correr los builds y cómo rehacer a mano la configuración de Unity si algo se pierde.

> Última actualización: 10 dic 2026. La configuración VR (OpenXR, modo teclado, altura en Acer) se probó en Quest 3S, Acer WMR con SteamVR + Oasis y Windows en modo teclado sobre la versión `EnergiaCieneticaUnity`. Tras integrarla en este repo (rama `integracion-openxr`) hay que volver a probar todo; ver [§12](#12-integración-con-el-repo-del-lab).

---

## Índice

1. [Resumen de builds](#1-resumen-de-builds)
2. [Cómo funciona por dentro](#2-cómo-funciona-por-dentro)
3. [PC con visores Acer WMR (SteamVR + Oasis)](#3-pc-con-visores-acer-wmr-steamvr--oasis)
4. [Meta Quest 2 / 3 / 3S](#4-meta-quest-2--3--3s)
5. [Modo teclado y mouse](#5-modo-teclado-y-mouse)
6. [Requisitos del proyecto Unity](#6-requisitos-del-proyecto-unity)
7. [Configuración automática (menú LabVR)](#7-configuración-automática-menú-labvr)
8. [Configuración manual en Unity, paso a paso](#8-configuración-manual-en-unity-paso-a-paso)
9. [Generar los builds](#9-generar-los-builds)
10. [Problemas conocidos y soluciones](#10-problemas-conocidos-y-soluciones)
11. [Historial: de dónde sale este proyecto](#11-historial-de-dónde-sale-este-proyecto)
12. [Integración con el repo del lab](#12-integración-con-el-repo-del-lab)

---

## 1. Resumen de builds

| Build | Archivo | Equipos | Requiere |
|---|---|---|---|
| Android | `EnergiaCinetica-v1.0.0-Quest.apk` | Quest 2, 3, 3S (también Quest 1 y Pro, sin probar) | Modo desarrollador en el visor para instalarlo |
| Windows | `EnergiaCinetica-v1.0.0-Windows.zip` | Acer WMR (SteamVR + Oasis), Quest por Link / Air Link / Steam Link, o PC sin visor | Windows 10/11 de 64 bits. Para VR: SteamVR o Meta Quest Link como runtime OpenXR activo |

Un solo `.exe` sirve para VR y para teclado:

| Cómo se abre | Qué hace |
|---|---|
| `EnergiaCinetica.exe` | **Automático**: si encuentra un visor usa VR; si no, entra en modo teclado. |
| `Iniciar - VR (SteamVR o Meta Link).bat` | Fuerza VR (argumento `-vr`). Si el visor no arranca, no cae a teclado. |
| `Iniciar - Teclado y mouse.bat` | Fuerza el modo teclado (argumento `-teclado`) aunque haya visor. |

---

## 2. Cómo funciona por dentro

```
                    ┌──────────── Android (Quest) ───────────┐
                    │ XR Plug-in Management inicia OpenXR    │
                    │ ANTES de cargar la escena              │
                    │ (Initialize XR on Startup = ON)        │
                    └────────────────────────────────────────┘

                    ┌──────────── Windows (.exe) ─────────────────────────────────────┐
                    │ Initialize XR on Startup = OFF                                   │
                    │ PlatformModeBootstrap (se crea solo al cargar la 1a escena):     │
                    │   -teclado          → modo escritorio                            │
                    │   sin argumento     → intenta OpenXR ─┬─ visor activo → VR       │
                    │                                       └─ falla / 3 s → teclado   │
                    │   -vr               → OpenXR sin caer a teclado                  │
                    │ Si entra a VR: reinicia el XR Origin para aplicar la altura      │
                    │ En cada escena nueva vuelve a aplicar el modo elegido            │
                    └──────────────────────────────────────────────────────────────────┘
```

- **OpenXR** es el estándar que usan todos los runtimes (SteamVR, Meta, WMR). El proyecto ya no depende del plugin de Oculus.
- En PC, **el runtime OpenXR activo** decide qué visor se usa. Solo puede haber uno activo a la vez (ver [§3.4](#34-elegir-steamvr-como-runtime-openxr) y [§4.4](#44-quest-desde-la-pc-link--air-link--steam-link)).
- Archivos clave:
  - `Assets/Components/Scripts/Platform/PlatformModeBootstrap.cs`: decide entre VR y teclado, y corrige la altura.
  - `Assets/Components/Scripts/Platform/DesktopModeController.cs`: controles de teclado y mouse.
  - `Assets/Components/Scripts/Platform/XRSpawnAligner.cs`: en VR, coloca al jugador en el punto de inicio de cada escena.
  - `Assets/Editor/ProjectSetup/ProjectSetup.cs`: configuración reproducible y builds (menú **LabVR**).
  - `Assets/Editor/ProjectSetup/SceneMigration.cs`: aplica a las escenas los ajustes de XR Origin, física y quiz (menú **LabVR → 0**).

---

## 3. PC con visores Acer WMR (SteamVR + Oasis)

### 3.1 Contexto

Microsoft retiró Windows Mixed Reality de Windows 11 (24H2 en adelante). **Oasis** es un driver de SteamVR que permite seguir usando los visores WMR (como los Acer) directamente en SteamVR, sin el Portal de Mixed Reality. La app no habla con Oasis: habla con **SteamVR por OpenXR**, y SteamVR usa Oasis para el visor.

```
EnergiaCinetica.exe ──OpenXR──▶ SteamVR (runtime OpenXR activo) ──driver──▶ Oasis ──▶ Acer WMR
```

### 3.2 Requisitos de la PC

- Windows 10/11 de 64 bits, con GPU compatible con VR.
- **Steam** y **SteamVR** instalados.
- **Oasis** instalado según las instrucciones de su autor. Instálalo desde su fuente oficial y sigue su guía: este documento no reemplaza la de Oasis.
- Controles de movimiento WMR emparejados por **Bluetooth** en Windows, si la guía de Oasis lo indica para tu modelo.
- Visor conectado por HDMI/DisplayPort y USB **antes** de abrir SteamVR.

> 📝 **Completar en el lab:** anotar aquí la versión de Oasis instalada y cualquier paso específico que se haya hecho en estas PCs (emparejamiento de controles, ajustes de Oasis, etc.).
>
> - Versión de Oasis: `________`
> - Pasos extra: `________`

### 3.3 Calibración de la sala en SteamVR (Room Setup)

La app toma la **altura del suelo** directamente de esta calibración. Si el suelo está mal aquí, también estará mal en la app.

1. Conecta el visor y abre **SteamVR**. El visor y los controles deben aparecer en verde.
2. Menú de SteamVR (☰) → **Room Setup**.
3. Elige **Standing Only** (solo de pie).
4. Sigue los pasos. Cuando pida la **altura del suelo**:
   - Coloca el visor **en el suelo**.
   - Pon la altura en **0** y confirma.
5. Verifica con el visor puesto que el piso de SteamVR Home (o de la cuadrícula) coincide con el piso real.

Repite la calibración si mueves el visor a otra sala o si el suelo se ve desfasado.

### 3.4 Elegir SteamVR como runtime OpenXR

1. SteamVR → ☰ → **Settings** (Ajustes).
2. Activa **Advanced Settings / Mostrar ajustes avanzados** si no se ven todas las pestañas.
3. Pestaña **OpenXR** → **Set SteamVR as OpenXR Runtime**.
4. Debe decir que SteamVR es el runtime actual.

> Si en esa PC también se usa un Quest con **Meta Quest Link**, la app de Meta puede reclamar el runtime OpenXR. Antes de usar los Acer, revisa este paso.

### 3.5 Ejecutar la app

1. Abre SteamVR con el visor detectado y la sala calibrada.
2. Abre `EnergiaCinetica.exe`, o `Iniciar - VR (SteamVR o Meta Link).bat` para forzar VR.
3. Debes quedar a tu altura real, con los pies en el piso de la escena.

Perfiles de control habilitados en Windows: **Microsoft Motion Controller (WMR)**, Oculus Touch, Meta Quest Touch Plus / Touch Pro, Valve Index, HTC Vive y Khronos Simple (genérico).

---

## 4. Meta Quest 2 / 3 / 3S

### 4.1 Activar el modo desarrollador (una vez por visor)

1. El visor debe estar vinculado a una cuenta de Meta que sea miembro de una **organización de desarrollador**. Se crea gratis en el portal de desarrolladores de Meta.
2. En el teléfono, app **Meta Horizon** → **Dispositivos** → selecciona el visor → **Configuración del visor** → **Modo desarrollador** → activar.
3. Reinicia el visor.

### 4.2 Instalar el APK (standalone)

Necesitas `adb`. Viene con Unity (`.../PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb`) o con las Android Platform Tools.

1. Conecta el visor a la computadora por USB-C.
2. Dentro del visor acepta **Permitir depuración USB** (marca "Permitir siempre desde esta computadora").
3. Verifica la conexión:
   ```bash
   adb devices
   ```
   Debe listar el visor como `device`. Si dice `unauthorized`, acepta el aviso dentro del visor.
4. Instala (con `-r` reemplaza una versión anterior):
   ```bash
   adb install -r EnergiaCinetica-v1.0.0-Quest.apk
   ```
5. En el visor: **Biblioteca** → filtro **Fuentes desconocidas** → **Energia Cinetica**.

Alternativa sin terminal: **Meta Quest Developer Hub** (MQDH) permite arrastrar el APK al visor.

### 4.3 Límites y guardián

- Configura el **límite (guardian)**, estacionario o de sala. La app usa el piso que define el visor.
- Si el piso se ve desfasado, vuelve a configurar la altura del suelo en los ajustes de límites del Quest.

### 4.4 Quest desde la PC (Link / Air Link / Steam Link)

Sirve para probar el `.exe` con un Quest.

| Opción | Runtime OpenXR que debe estar activo |
|---|---|
| **Meta Quest Link** (cable) o **Air Link** | **Meta Quest Link**: app Meta Quest Link en PC → Configuración → General → *OpenXR Runtime* → **Set Meta Quest Link as active** |
| **Steam Link** (inalámbrico vía SteamVR) | **SteamVR** ([§3.4](#34-elegir-steamvr-como-runtime-openxr)) |

Después abre `EnergiaCinetica.exe`.

> ⚠️ En una PC compartida con Acer y Quest, el runtime OpenXR activo es **uno solo**. Al cambiar de visor, cambia el runtime.

---

## 5. Modo teclado y mouse

Se activa solo cuando no hay visor, o con `Iniciar - Teclado y mouse.bat`.

| Tecla | Acción |
|---|---|
| WASD / flechas | Mover (Shift para correr) |
| Clic derecho + mover mouse | Mirar alrededor |
| Clic izquierdo | Botones, sliders, agarrar el skater (mantener) |
| Rueda | Acercar o alejar el objeto agarrado |
| Espacio | "Activar" (equivale al gatillo de activación) |
| R | Reiniciar el skater |
| H | Mostrar u ocultar la ayuda en pantalla |

Cómo funciona: el control derecho de XRI se coloca en la cámara y apunta hacia el cursor, y el clic izquierdo hace de gatillo. Así los botones, sliders y agarrar usan **exactamente los mismos eventos que en VR**, sin lógica duplicada. La línea del rayo se oculta (ver [§10](#10-problemas-conocidos-y-soluciones)).

---

## 6. Requisitos del proyecto Unity

### 6.1 Software

| Elemento | Versión |
|---|---|
| Unity Editor | **2022.3.62f3** (no usar otra versión sin probar) |
| Módulos de Unity Hub | **Android Build Support** (+ OpenJDK, Android SDK & NDK Tools) y **Windows Build Support (Mono)** |
| Git | Cualquiera reciente. El repo no usa Git LFS: ningún archivo pasa de 100 MB |

> Desde macOS se pueden generar el APK y el `.exe`, pero el `.exe` solo se prueba en Windows.

### 6.2 Paquetes (`Packages/manifest.json`)

| Paquete | Versión | Notas |
|---|---|---|
| `com.unity.xr.openxr` | 1.14.3 | Reemplaza a `com.unity.xr.oculus` (eliminado) |
| `com.unity.xr.interaction.toolkit` | 2.6.4 | XRI: rayos, agarre, UI |
| `com.unity.xr.management` | 4.5.0 | XR Plug-in Management |
| `com.unity.inputsystem` | (dependencia) | El proyecto usa **solo** el Input System nuevo (`activeInputHandler = 1`) |

Se eliminaron:
- `com.unity.xr.oculus`: plugin de Oculus, incompatible con SteamVR.
- `com.coplaydev.unity-mcp`: plugin de desarrollo instalado por git. La simulación no lo usa y rompía la resolución de paquetes.

### 6.3 Configuración esperada (resumen)

| Ajuste | Windows (Standalone) | Android (Quest) |
|---|---|---|
| XR loader | OpenXR | OpenXR |
| Initialize XR on Startup | **OFF** (lo hace `PlatformModeBootstrap`) | **ON** |
| Render Mode (OpenXR) | Single Pass Instanced | Single Pass Instanced (multiview) |
| Feature group | – | **Meta Quest Support** (Quest, Quest 2, Pro, 3, 3S) |
| Interaction profiles | Microsoft Motion Controller, Oculus Touch, Meta Quest Touch Plus, Meta Quest Touch Pro, Valve Index, HTC Vive, Khronos Simple | Oculus Touch, Meta Quest Touch Plus, Meta Quest Touch Pro |
| Scripting backend | Mono | **IL2CPP** |
| Arquitectura | x86_64 | **ARM64** |
| Graphics API | Direct3D 11 (por defecto) | **Vulkan** (OpenGLES no es compatible con Gamma en OpenXR) |
| Color space | Gamma | Gamma |
| Min / Target API | – | Min **29** / Target automático |
| Orientación | – | Landscape Left |
| Compresión de texturas | – | ASTC |
| Package name | – | `com.LabVRFime.EnergiaCinetica` |
| Company / Product | LabVR FIME / Energia Cinetica | igual |
| Versión | 1.0.0 | 1.0.0 (versionCode 1) |

En las dos escenas (`Assets/Scenes/1 UI Inicio.unity` y `Assets/Scenes/2 Fisica Simulacion.unity`):

| Objeto | Ajuste | Valor |
|---|---|---|
| XR Origin (XR Rig) → componente XR Origin | **Tracking Origin Mode** | **Floor** |
| XR Origin (XR Rig) → componente XR Origin | Camera Y Offset | 1.1176 (solo se usa en modo Device; en Floor se ignora) |
| XR Origin (XR Rig) → Transform | **Scale** | **1** (estaba en 0.492). *Position Y* = piso: -1.343 en `2 Fisica Simulacion`; -2.768 en `1 UI Inicio` (panel de inicio a 1.4 m) |
| Left/Right Hand With Colliders | Scale | **1** (el prefab Oculus Hands es de tamaño real) |

En `2 Fisica Simulacion`, en el **XR Origin (XR Rig)**: *Left Controller* y *Right Controller* **activos**, y `CharacterControllerDriver` en *Locomotion System → move*.

En `2 Fisica Simulacion`, objeto **EJ1 - Character** (el patinador):

| Componente | Ajuste |
|---|---|
| `ChangeMassScript` | **Encendido**. `alturaFondoY` = altura del centro del patinador en el fondo de la rampa (-0.4103) |
| `KinematicSkater`, `RampaDinamica` | **Apagados** (física anterior, se conservan por referencia) |
| `Rigidbody` | Use Gravity ✅, Is Kinematic ❌ |
| `SkaterVRController` | Alineación a la rampa, respawn si cae (`floorYThreshold` = -0.9103) y vibración al agarrar |
| `XRGrabInteractable` | Attach Transform = hijo `AttachTransform` |
| Sliders Masa / Gravedad / Fricción | Rango 0–100, enteros. Gravedad inicia en 50 (= 1 g) |

En cada **UI - Preguntas** (Práctica 1 y 2), el objeto **GameManager Original** tiene además `QuizFeedback`.

---

## 7. Configuración automática (menú LabVR)

**Escenas:** **LabVR → 0. Migrar escenas (integración)** (o `-executeMethod SceneMigration.MigrateAll`) deja las escenas como en la tabla de la §6.3. Se puede correr las veces que haga falta.

**Proyecto:** todo lo demás de la [§6.3](#63-configuración-esperada-resumen) se aplica con:

- **Editor:** menú **LabVR → 1. Configurar OpenXR y Player Settings**.
- **Terminal:**
  ```bash
  # macOS: /Applications/Unity/Hub/Editor/2022.3.62f3/Unity.app/Contents/MacOS/Unity
  # Windows: "C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe"
  Unity -batchmode -quit -projectPath . -executeMethod ProjectSetup.ConfigureAll -logFile config.log
  ```

Al terminar, el log muestra líneas `[ProjectSetup]` con los loaders, las features activadas, los dispositivos Quest y el resultado de la validación de OpenXR. Los avisos `[Optional]` (PoseControl / StickControl) se pueden ignorar.

Úsalo después de actualizar paquetes, si alguien cambió ajustes por error o al clonar en una máquina nueva.

---

## 8. Configuración manual en Unity, paso a paso

Sirve si no se puede usar el menú LabVR o si hace falta revisar o cambiar un ajuste puntual.

### 8.1 Instalar OpenXR y quitar Oculus

1. **Window → Package Manager**.
2. *Packages: In Project* → **Oculus XR Plugin** → **Remove**.
3. *Packages: Unity Registry* → **OpenXR Plugin** → **Install**.
4. Si aparece un aviso para habilitar el nuevo Input System o reiniciar el editor, acepta.

### 8.2 XR Plug-in Management

**Edit → Project Settings → XR Plug-in Management**.

**Pestaña Windows (monitor):**
1. Marca **OpenXR**. Desmarca *Oculus* si sigue apareciendo.
2. **Desmarca "Initialize XR on Startup"**. ⚠️ Es importante: si queda encendido, el modo teclado y la detección automática dejan de funcionar como se espera.

**Pestaña Android (robot):**
1. Marca **OpenXR**.
2. Marca el grupo **Meta Quest feature group**.
3. Deja **"Initialize XR on Startup" marcado**.

### 8.3 OpenXR (features y perfiles)

**Project Settings → XR Plug-in Management → OpenXR**.

**Pestaña Windows:**
1. **Render Mode:** *Single Pass Instanced*.
2. **Enabled Interaction Profiles** → **+** y agrega:
   - Microsoft Motion Controller Profile (Acer WMR)
   - Oculus Touch Controller Profile
   - Meta Quest Touch Plus Controller Profile (Quest 3/3S)
   - Meta Quest Touch Pro Controller Profile
   - Valve Index Controller Profile
   - HTC Vive Controller Profile
   - Khronos Simple Controller Profile

**Pestaña Android:**
1. **Render Mode:** *Single Pass Instanced*.
2. **Enabled Interaction Profiles:** Oculus Touch, Meta Quest Touch Plus y Meta Quest Touch Pro.
3. **OpenXR Feature Groups** → *Meta Quest* → **Meta Quest Support** marcado → ⚙️ → en **Target Devices** marca Quest, Quest 2, Quest Pro, Quest 3 y Quest 3S.

### 8.4 Validación

**Project Settings → XR Plug-in Management → Project Validation** (o el ícono ⚠️ junto a OpenXR):
- Corrige todo lo marcado en **rojo**. El botón *Fix* suele bastar.
- Los avisos *[Optional]* se pueden ignorar.
- ⚠️ No aceptes un *Fix* que cambie el **Color Space a Linear** sin probar antes: cambia cómo se ven los materiales. Por eso se usa Vulkan en Android.

### 8.5 Player Settings

**Edit → Project Settings → Player**.

Comunes:
- *Company Name:* `LabVR FIME`, *Product Name:* `Energia Cinetica`, *Version:* `1.0.0`.
- *Resolution and Presentation → Run In Background:* ✅ (evita pausas cuando SteamVR toma el foco).

Pestaña **Windows**:
- *Other Settings → Scripting Backend:* **Mono**.

Pestaña **Android**:
- *Other Settings → Rendering:* desmarca **Auto Graphics API** y deja solo **Vulkan**.
- *Identification:* Package Name `com.LabVRFime.EnergiaCinetica`, *Minimum API Level* **Android 10 (API 29)**, *Target API Level* **Automatic**, *Bundle Version Code* `1` (súbelo en cada release).
- *Configuration:* Scripting Backend **IL2CPP**, Target Architectures solo **ARM64**.
- *Resolution and Presentation → Default Orientation:* **Landscape Left**.

**File → Build Settings → Android → Texture Compression:** **ASTC**.

### 8.6 XR Origin de la escena

1. Abre `Assets/Scenes/1 UI Inicio.unity`.
2. Selecciona **XR Origin (XR Rig)**.
3. En el componente **XR Origin**, pon **Tracking Origin Mode = Floor**.
4. Guarda la escena y repite con `Assets/Scenes/2 Fisica Simulacion.unity`.

> ⚠️ No lo dejes en *Not Specified*: cada runtime lo interpreta distinto y en SteamVR + WMR el usuario aparece flotando.

### 8.7 Cambios manuales frecuentes

| Quiero... | Dónde |
|---|---|
| Agregar otro tipo de control (otro visor de PC) | §8.3 → Windows → Interaction Profiles → + |
| Que el `.exe` siempre arranque en VR, sin detección | Usa el `.bat` "Iniciar - VR". No actives *Initialize XR on Startup* |
| Cambiar la altura de ojos del modo teclado | `DesktopModeController` → `eyeHeight` (1.6 m por defecto) |
| Cambiar la velocidad o sensibilidad del modo teclado | `DesktopModeController` → `walkSpeed`, `runSpeed`, `lookSensitivity` |
| Mover la rampa o el patinador | Vuelve a correr **LabVR → 0** para recalcular `alturaFondoY` y `floorYThreshold`, o ajústalos a mano en el Inspector |
| Cambiar las respuestas correctas de un quiz | En el botón correcto, su `OnClick` debe llamar a `GameManager.correctAnswer`. `QuizFeedback` lo detecta solo. También se puede llenar `QuizFeedback → correctIndices` (0 = A, 1 = B...) |
| Cambiar el rango de gravedad o fricción | `change_mass_script.cs` → `UpdateGravity` (0.1 g a 2 g) y `UpdateFriction` (0 a 0.35) |
| Cambiar cuánto espera a que arranque el visor | `PlatformModeBootstrap` → `DisplayStartTimeout` (3 s) |
| Subir la versión | Player → Version (y en Android, Bundle Version Code). También `Version` / `AndroidVersionCode` en `ProjectSetup.cs` |
| Quitar el permiso de seguimiento ocular del APK | Quita *Meta Quest Touch Pro Controller Profile* de la pestaña Android (§8.3) y vuelve a compilar. Pendiente de verificar que ese perfil sea el que lo agrega |

---

## 9. Generar los builds

### Desde el editor

- **LabVR → 2. Build Android (Quest APK)** → `Builds/Android/EnergiaCinetica.apk`
- **LabVR → 3. Build Windows (VR + teclado)** → `Builds/Windows/` (incluye los `.bat` y `LEEME.txt`)

O de forma manual: **File → Build Settings**, elige la plataforma, *Switch Platform* y *Build*. Las escenas `1 UI Inicio` y `2 Fisica Simulacion` deben estar en la lista, en ese orden. Si compilas Windows a mano, copia los `.bat` de un build anterior o usa el menú LabVR para generarlos.

### Desde la terminal

```bash
Unity -batchmode -quit -projectPath . -buildTarget Win64   -executeMethod ProjectSetup.BuildWindows -logFile build_win.log
Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod ProjectSetup.BuildAndroid -logFile build_android.log
```

Busca en el log la línea `[ProjectSetup] Build ...: Succeeded`. El código de salida es distinto de 0 si el build falla.

### Para un release

1. Prueba el APK en un Quest y el `.exe` en un Acer y en modo teclado.
2. Comprime `Builds/Windows/` como `EnergiaCinetica-vX.Y.Z-Windows.zip` y renombra el APK como `EnergiaCinetica-vX.Y.Z-Quest.apk`.
3. Sube ambos al release de GitHub. `Builds/` está en `.gitignore` y no se commitea.

---

## 10. Problemas conocidos y soluciones

| Síntoma | Causa | Solución (ya aplicada) |
|---|---|---|
| En los Acer (y en el `.exe` en general) el usuario aparece ~1.1 m por encima del suelo, aunque SteamVR se vea bien | En Windows, XR arranca **después** de cargar la escena. Cuando corre `XROrigin.Start()` aún no hay subsistemas XR, y `SetupCamera()` se da por inicializado sin aplicar el modo de seguimiento: el *Camera Offset* conserva los 1.1176 m de la escena **más** la altura real del visor | `PlatformModeBootstrap.ReinitializeXROrigins()` reasigna `RequestedTrackingOriginMode` cuando el visor está activo. Además, el XR Origin usa **Floor** de forma explícita. Commits `a5bc646` y `08dd34e` |
| Círculos o semicírculos azules y rojos alrededor del cursor en modo teclado | El rayo del control sale desde la cámara hacia el cursor y la línea (`XRInteractorLineVisual`) se veía de frente | Se ocultan la línea, la retícula y los modelos del control en modo escritorio. Commit `28d032d` |
| Al pulsar *Inicio* (escena `2 Fisica Simulacion`) desaparecen los controles | En el repo, *Left Controller* y *Right Controller* estaban guardados como inactivos en esa escena desde el commit `a111b7b` (27 mar 2025) | `SceneMigration` los vuelve a activar |
| El jugador aparece desplazado del punto de inicio, pegado a una pared o del otro lado | Con OpenXR y Tracking Origin = *Floor*, el origen es el **centro del área de juego** (guardián / Room Setup), no donde está parada la persona | `XRSpawnAligner` coloca la cabeza sobre el XR Origin y la orienta hacia su frente en cada escena |
| La cabeza atraviesa paredes al moverse con el joystick | El `CharacterController` del rig se quedaba en el centro del rig y no seguía a la cabeza | `CharacterControllerDriver` en *Locomotion System → move*. Caminar físicamente a través de una pared sigue siendo posible, como en cualquier app VR |
| El jugador se siente chaparro (mide la mitad) | El XR Origin tenía **escala 0.492** y estaba 25 cm sobre el piso. La sala está a escala real | `SceneMigration` pone el rig a escala 1 sobre el piso (`Piso salon`, y = -1.343), deja las manos a escala 1 (tamaño real) y ajusta el `CharacterController` (1.7 m, radio 0.25) |
| Al terminar el quiz la puerta gira pero no deja pasar | La pared `Pared Puerta 3` tenía, además de su MeshCollider con el hueco, un BoxCollider que tapaba la pared completa. Y a -65° la hoja quedaba en diagonal | `SceneMigration` apaga ese BoxCollider y abre la puerta a -90°. `QuizFeedback` abre la puerta al **terminar** el quiz |
| Error de validación "Gamma Color Space is not supported when using OpenGLES" | OpenXR en Android no permite Gamma + OpenGLES | Android usa **Vulkan** |
| "At least one interaction profile must be added" | Las features de OpenXR se crean de forma diferida y no se activaban en la primera configuración | `ProjectSetup` llama a `FeatureHelpers.RefreshFeatures()` antes de activarlas |
| Package Manager: *"Project has invalid dependencies: com.coplaydev.unity-mcp ... git"* | Paquete de desarrollo instalado por git | Se quitó del manifest |
| El APK pide permiso de seguimiento ocular | Lo agrega alguno de los perfiles de Meta habilitados | En Quest 2/3/3S no tiene efecto. Ver §8.7 para quitarlo |
| El `.exe` abre en teclado aunque haya visor | El runtime OpenXR activo no es el del visor conectado, o SteamVR / Link no estaba abierto | Abre SteamVR o Link **antes**, revisa el runtime activo (§3.4 / §4.4) o usa el `.bat` de VR para ver el error en el log |

**Logs de la app en Windows:** `%USERPROFILE%\AppData\LocalLow\LabVR FIME\Energia Cinetica\Player.log`. Busca las líneas `[PlatformMode]`, que indican qué modo eligió y por qué.

**Logs del APK:** `adb logcat -s Unity`.

---

## 11. Historial: de dónde sale este proyecto

Había varias copias del proyecto. Se compararon por contenido (scripts, historial de git, hashes de archivos), no por fecha de modificación, porque Windows y Finder mostraban fechas engañosas.

| Copia | Qué es |
|---|---|
| `FISICA2022.3.12` | Prototipo original (ago–oct 2024). 4 scripts, 1 escena. Eliminado |
| `Build Fisica Cinetica 0.5V` | Build del ~12 feb 2025 (commit `dfbfee6` del repo). Eliminado |
| `Simulacion-Energia-Cinetica-V4` (= zip "V5-1-10-2025") | Repo `LabVR-Fime/SimulacionFisicaEnergia`, rama `Emmanuel_test` (último commit 26 may 2025) más cambios sin subir del 1 oct 2025 (modo escritorio), ahora respaldados en la rama `respaldo/escritorio-oct-2025` |
| `EnergiaCieneticaUnity-main` | Repo aparte `EnergiaCieneticaUnity` (commit `22644917`). **Sale del commit `c673b60` (24 ene 2025)** del repo del lab: 509 de 520 archivos son idénticos. Reescribe el quiz, la física de energía, la gráfica de pastel y el agarre del skater, pero no tiene los 33 commits posteriores del lab (pizarrón, escenario completo, instrucciones, escena de inicio, manos animadas, scripts de altura y gravedad) |
| `EnergiaCinetica-VR` | `EnergiaCieneticaUnity-main` + migración a OpenXR + modo teclado + arreglos de altura y cursor. Proyecto local de prueba, no se subió |

Se decidió **unificar todo en este repo** (`LabVR-Fime/SimulacionFisicaEnergia`, rama `main`). Ver §12.

### Commits del proyecto de prueba `EnergiaCinetica-VR` (referencia)

| Commit | Cambio |
|---|---|
| `f0fdb96` | Importación del proyecto original sin cambios |
| `8f6d400` | Migración de Oculus a OpenXR, modo teclado, menú LabVR, README |
| `28d032d` | Ocultar la línea del rayo en modo teclado (círculos alrededor del cursor) |
| `08dd34e` | XR Origin en modo Floor |
| `a5bc646` | Reinicializar el XR Origin tras arrancar XR en PC (altura en Acer) |

---

## 12. Integración con el repo del lab

La versión estable se armó en este repo, a partir de `Emmanuel_test`, con lo mejor de las dos líneas:

| Viene del repo del lab | Viene de `EnergiaCieneticaUnity` (servicio social ago–dic 2026) |
|---|---|
| Escenario del aula, pizarrón, manos animadas, Y Bot | Física de energía con conservación (Ec + Ep + térmica constante), gravedad 0.1 g–2 g, fricción, masa, cámara lenta sin tocar `Time.timeScale` |
| Escena de inicio (`1 UI Inicio`) y Práctica 1 y 2 con instrucciones | Quiz con retroalimentación verde/rojo, calificación y reintentar (`QuizFeedback`) |
| `GameManager` de instrucciones y puerta (sin cambios) | `SkaterVRController` (alineación a la rampa, respawn, vibración) y gráfica de pastel con `SetEnergies` |
| | OpenXR, modo teclado y corrección de altura en Acer |

Decisiones:

- **Física:** se usa la nueva. `KinematicSkater` (seguía 19 puntos fijos) y `RampaDinamica` quedan en el objeto, **apagados**. La altura cero es el fondo de la rampa, calculado por `SceneMigration`.
- **Quiz:** el `GameManager` del repo se conserva porque también controla instrucciones y puertas. `QuizFeedback` se agrega solo en los paneles de preguntas, detecta la respuesta correcta de los `OnClick` existentes y apaga esas llamadas para controlar el avance.
- **Modo escritorio de oct 2025** (`DesktopMouseLook`, cambios a `PlayerController` y a las input actions): reemplazado por `DesktopModeController`. Se guardó tal cual en la rama `respaldo/escritorio-oct-2025`.
- **Unity** pasó de 2022.3.12f1 a **2022.3.62f3**.

### Pendiente heredado del repo: Práctica 2

La Práctica 2 (el salón detrás de la puerta) **quedó sin terminar en el repo**. Se agregó en el commit `372451e` (4 mar 2025, "Nueva practica agregada"), cuya descripción dice *"Funciones basicas por agregar"*, y ningún commit posterior la completó:

- Tiene los paneles copiados de la Práctica 1 (instrucciones, quiz, pausa/play/reset, gráfica), pero **no tiene rampa ni patinador** ni ningún script que mueva la simulación. Solo hay dos esferas estáticas (`Modelos/Obj1`, `Obj2`) y unos límites de rampa.
- El script `practica_colliders.cs` (pausa, reset y cámara lenta para un objeto) se creó para ella, pero no está puesto en ningún objeto.
- Su quiz tiene las mismas respuestas detectadas que la Práctica 1 (A, C, A): probablemente se copió sin cambiar.
- En la rama `Test` (abr 2025) hay pruebas de otro script de física (`MassScript2/PhysicsSimulator.cs`) que nunca se unieron a `Emmanuel_test`.

### Lista de pruebas antes del release

- [ ] Quest (APK): inicio → simulación, agarrar patinador, sliders, pausa/play/reset, cámara lenta, gráfica, altura.
- [ ] Quest: quiz de Práctica 1 y 2 (colores, calificación, reintentar), instrucciones y puerta.
- [ ] Acer (SteamVR + Oasis): altura de piso en **las dos escenas**, controles WMR.
- [ ] Windows sin visor: modo teclado en las dos escenas (al cambiar de escena debe seguir en teclado).
- [ ] Energías: con fricción 0 la térmica se queda en ~0; con fricción la suma se conserva.
- [ ] Respawn: si el patinador cae al piso, vuelve al inicio.
