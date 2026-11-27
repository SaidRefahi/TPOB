# 🤖 Two Pilots, One Robot (TPOB)

**Two Pilots, One Robot (TPOB)** es un videojuego multijugador cooperativo asimétrico en 3D desarrollado en **Unity 6000.3.7f1 (URP)**. Dos jugadores pilotean de forma coordinada distintas mitades físicas de un mismo robot (**Piernas** y **Torso**), alternando estratégicamente entre operar como dos módulos independientes o unificarse en una única máquina pesada para resolver puzzles mecánicos, sortear peligros ambientales y superar salas de prueba cooperativas tanto en **Modo Online** como en **Modo Local**.

---

## 🎮 Pilares de Gameplay

1. **Cooperación Asimétrica Real:** Ningún jugador es secundario. **Piernas** gobierna la locomoción, el salto, las paredes magnéticas y la demolición física con patada cargada; **Torso** controla el apuntado 360°, el agarre de precisión, los lanzamientos balísticos, la catapulta elástica y el electromagnetismo.
2. **Fusión & Separación Táctica + Swap de Roles:** Conmutación fluida entre dos cuerpos ágiles separados y un robot combinado con doble poder motriz, con posibilidad de intercambiar roles (**Piernas ⇄ Torso**) tanto en el Lobby como desde el menú de Pausa en plena partida.
3. **Animación Procedural Expresiva y Comedia Física:** Marcha cuadrúpeda de mangueras metálicas por curvas Bézier (`LegsSplineHoseAnimator`), brazos/dedos articulados con gateo procedural (`TorsoProceduralArms`), volteretas físicas (`TumbleController`) y silueta X-Ray / transparencia dinámica de muros para legibilidad total.
4. **Cero Garbage Collection (Zero-GC) y Validación Estática:** Toda la simulación física y bucles calientes (`Update`, `FixedUpdate`, `LateUpdate`, `OnTick`) operan sin asignaciones en el heap, auditados mecánicamente por analizadores Roslyn (`AGY0001`–`AGY0031`, `UNT0002`–`UNT0046`).

---

## 🕹️ Esquema de Controles (Reasignables en Opciones)

### 🦵 Jugador 1: PIERNAS (Locomoción, Paredes Magnéticas y Demolición)
| Acción | Teclado | Gamepad |
| :--- | :--- | :--- |
| **Moverse / Pivotar** | `W, A, S, D` | `Stick Izquierdo` |
| **Saltar** | `Espacio` | `Botón Sur (A)` |
| **Sprint / Carrera Rápida** | `Shift Izquierdo` | `Gatillo Izquierdo (LT)` |
| **Patada Física (Simple / Cargada)** | `F` (Mantener para cargar) | `Botón Oeste (X)` |
| **Acoplarse / Desacoplarse** | `R` | `Botón Norte (Y)` |

### 🤖 Jugador 2: TORSO (Manipulación, Catapulta y Electromagnetismo)
| Acción | Teclado / Ratón | Gamepad |
| :--- | :--- | :--- |
| **Apuntado Torreta 360°** | `Ratón (Cursor)` | `Stick Derecho` |
| **Gateo Procedural (Separado)**| `W, A, S, D` | `Stick Izquierdo` |
| **Agarrar / Soltar / Palancas / Catapulta** | `Click Izquierdo` / `E` | `Gatillo Derecho (RT)` |
| **Lanzamiento Balístico** | `Click Derecho` / `Q` | `Botón Superior Derecho (RB)` |
| **Rayo Magnético Tractor** | `Shift` / `C` | `Gatillo Izquierdo (LT)` |
| **Acoplarse / Desacoplarse** | `R` | `Botón Norte (Y)` |

---

## 🛠️ Stack Tecnológico y Arquitectura

* **Red y Multijugador:** [PurrNet](https://purrnet.dev/) — Modelo **Listen Server Autoritativo** con `PurrTransport` (código de sala `TPOB-XXXX`, NAT Punchthrough UDP P2P y Relay de respaldo), sincronización por tick (`ITick`), serialización binaria manual `IPacked` + `QuantizedPacking` (`GamePackerInitializer`), `NetworkTransform` y `SyncVar<T>`.
* **Inyección de Dependencias:** [VContainer](https://vcontainer.hadashikick.jp/) — Jerarquía desacoplada de `GameLifetimeScope` (servicios globales persistentes) y `RoomLifetimeScope` (ciclo de vida por sala) con `NetworkPrefabInjector`.
* **Asincronismo Zero-GC:** [UniTask](https://github.com/Cysharp/UniTask) — Cargas asíncronas de escenas (`SceneModule`), secuencias de respawn y transiciones sin corrutinas `IEnumerator`.
* **Cámara y Visibilidad:** [Cinemachine 3.x](https://unity.com/features/cinemachine) — `CinemachineTargetGroup` adaptativo, `CinemachineImpulseSource`, `WallTransparencyCoordinator` y `PlayerXRaySilhouette`.
* **Jugo y Micro-animaciones:** [DOTween](http://dotween.demigiant.com/) — *Squash & Stretch* procedural, botones reactivos (`UIButtonPolish`), pulsadores elásticos y apertura de compuertas.
* **Localización y Configuración:** `LocalizationService` (Español / Inglés en caliente) y `SettingsService` con *Input Rebinding* persistente.
* **Calidad y Testing:** Analizadores Roslyn personalizados en `Assets/Analyzers/` (`Antigravity.Unity.Analyzers` + `Microsoft.Unity.Analyzers`) y suite automatizada **EditMode Unit Tests** (`Game.Editor.Tests.asmdef`).

---

## 🏛️ Campaña Actual (`EditorBuildSettings`)

El flujo ejecutable actual está compuesto por **7 escenas activas** gestionadas por [LevelManager.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Network/Services/LevelManager.cs):

1. **`Boot.unity`:** Inicialización DI (`GameLifetimeScope`), Menú Principal (Modo Local, Host Online con código `TPOB-XXXX`, Unirse a Sala, Opciones/Rebinding/Idioma) y Lobby con selección/swap de roles y selector de nivel.
2. **`Room_1.unity` (`Level_1`):** Coordinación inicial, `CatapultMechanism` (catapulta elástica cooperativa), `LeverSwitch`, `TargetButton` y `SlidingDoor` (×2).
3. **`Room_2.unity` (`Level_2`):** Tracción magnética y demolición con `HeavyMagneticDoor`, `BreakableWall` y `PushableBox` (×2).
4. **`Room_3.unity` (`Level_3`):** Sincronización de pesos y carga con `WeightPlatform` (×3), `GrabbableBox` (×3), `BreakableWall` y `SlidingDoor` (×3).
5. **`Room_4.unity` (`Level_4`):** Superficies verticales y llaves con `MagneticWall` (×2), `MagneticKey`, `PuzzleSocket`, `WeightPlatform`, `GrabbableBox` y `BreakableWall`.
6. **`Room_5.unity` (`Level_5`):** Circuito avanzado multi-etapa con `MagneticWall` (×8), `MagneticKey` (×2), `PuzzleSocket` (×2), `WeightPlatform`, `GrabbableBox`, `BreakableWall` y `SlidingDoor` (×3).
7. **`Victory.unity`:** Pantalla de victoria final (`VictoryPresenter`) con retorno limpio al menú principal.

*(El diseño conceptual expandido de 10 salas se conserva documentado en [[Docs/01_GDD]].)*

---

## 🚀 Flujo de Partida y Modos de Juego

1. **Modo Local (`IsLocalMode`):** Selección directa de sala desde el Menú Principal; `TPOBPlayerSpawner` instancia localmente a **Piernas** y **Torso** en la misma PC sin requerir conexión a Internet.
2. **Modo Online (`PurrTransport`):**
   * **Host:** Genera un código `TPOB-XXXX` copiable en un clic, levanta el servidor autoritativo en su PC y abre el Lobby.
   * **Cliente:** Ingresa el código `TPOB-XXXX` y negocia conexión directa UDP P2P (con fallback automático a Relay si el firewall lo impide).
3. **Durante la Partida:**
   * **Menú de Pausa Sincronizado (`Escape` / `Start`):** Estado de pausa replicado por red (`RobotCoordinator._isGamePaused`), con opción de **Intercambiar Roles** en caliente, Opciones/Controles y desconexión limpia.
   * **Diagnóstico en Vivo:** `PerformanceMonitor` (`F3`) y `ConnectionHUD` (`F10`).

---

## 📚 Documentación Técnica Detallada

En la carpeta [Docs/](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/) se encuentra la base de conocimiento completa:
* [00_Index.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/00_Index.md): Índice general y mapa de contenidos (MOC).
* [01_GDD.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/01_GDD.md): Game Design Document (roles, mecánicas actuales, campaña actual y visión expandida).
* [02_Arquitectura.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/02_Arquitectura.md): Arquitectura de software, `IPacked` Bit-Packing, VContainer, UniTask y analizadores.
* [03_Diagramas.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/03_Diagramas.md): Diagramas Mermaid de clases reales, flujos de red, ensamblados `.asmdef` y Composite.
* [04_Plan_de_Implementacion.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/04_Plan_de_Implementacion.md): Historial y fases de producción ejecutadas.
* [05_Plantilla_Para_Notion.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/05_Plantilla_Para_Notion.md): Dashboard exportable para Notion actualizado al estado real.
* [06_UI_Lobby_Pausa_Plan_de_Implementacion.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/06_UI_Lobby_Pausa_Plan_de_Implementacion.md): Arquitectura de Menú Principal, Modo Local, Lobby, Swap de Roles, Pausa, Idioma y Rebinding.
* [07_Animacion_Procedural_Piernas_Plan_de_Implementacion.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/07_Animacion_Procedural_Piernas_Plan_de_Implementacion.md): Sistema procedural Bézier Spline Hose (`LegsSplineHoseAnimator`) y brazos articulados (`TorsoProceduralArms`).
* [08_Patrones_de_Diseno_Gameplay.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/08_Patrones_de_Diseno_Gameplay.md): Los 9 patrones de diseño aplicados al gameplay en tiempo de ejecución.
* [09_Auditoria_Arquitectura_y_UnitTests.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/09_Auditoria_Arquitectura_y_UnitTests.md): Auditoría de ensamblados, cuantización Bit-Packed y suite de Unit Tests.
* [10_Sistema_Online_y_Arquitectura_de_Red.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/10_Sistema_Online_y_Arquitectura_de_Red.md): Funcionamiento detallado del Listen Server, `PurrTransport`, P2P vs. Relay y sincronización.
* [11_Plan_Maestro_y_Guia_Online.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Docs/11_Plan_Maestro_y_Guia_Online.md): **Estudio de optimización máxima del Online, reducción de Input Lag e Invariantes Innegociables.**
* [AGENTS.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/AGENTS.md) y [Errors.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Errors.md): Reglas del proyecto, analizadores Roslyn y catálogo de lecciones aprendidas.
