# 🚀 Programa de Implementación: Two Pilots, One Robot (TPOB)

> **Resumen del Proyecto:** Two Pilots, One Robot es un juego cooperativo asimétrico 2P en **Unity 6000.3.7f1 (URP)** donde dos jugadores controlan las mitades físicas de un robot (**Piernas** y **Torso**), alternando entre Fusión y Separación tanto en **Modo Online** (`PurrTransport` con código de sala) como en **Modo Local**.
> **Tecnologías Clave:** PurrNet (Listen Server Autoritativo + `IPacked` Bit-Packing), VContainer (DI), UniTask (Zero-GC), Cinemachine 3.x, Bezier Spline IK, DOTween, Tri-Inspector, Roslyn Analyzers (`AGY0001`–`AGY0031`) y NUnit EditMode Tests.

---

## 📊 Dashboard de Fases y Progreso (Core & Gameplay)

- [x] **Fase 1:** Configuración de ensamblados `.asmdef`, PurrNet y `GameLifetimeScope` `[COMPLETADA]`
- [x] **Fase 2:** Capa Global: `GameManager` (`IsLocalMode`) y `LevelManager` con UniTask `[COMPLETADA]`
- [x] **Fase 3:** Capa de Sala: `RoomController`, `TPOBPlayerSpawner` y `SyncVar<RoomState>` `[COMPLETADA]`
- [x] **Fase 4:** Jugador 1 (**Piernas**): Locomoción, salto, botas magnéticas y patada cargada `[COMPLETADA]`
- [x] **Fase 5:** Jugador 2 (**Torso**): Torreta 360°, gateo, agarre, lanzamiento e imán `[COMPLETADA]`
- [x] **Fase 6:** Sistema de Comandos (`IPlayerCommand`, `CommandInvoker`, `PlayerCommandPacket`) `[COMPLETADA]`
- [x] **Fase 7:** Fusión y Separación del Robot (`RobotCoordinator`, `FusionStrategy`, `SeparationStrategy`) `[COMPLETADA]`
- [x] **Fase 8:** Cinemachine 3.x Adaptativa, `WallTransparencyCoordinator` y `PlayerXRaySilhouette` `[COMPLETADA]`
- [x] **Fase 9:** Bus de Eventos y Audio Zero-GC (`GameEventBus`, `NetworkEventRelay`, `NetworkAudioRelay`) `[COMPLETADA]`
- [x] **Fase 10:** Composite Pattern y Puzzles (`CatapultMechanism`, `HeavyMagneticDoor`, `MagneticWall`, `PuzzleSocket`, `WeightPlatform`, `TargetButton`, `LeverMechanism`, `SlidingDoor`, `BreakableWall`) `[COMPLETADA]`
- [x] **Fase 11:** Muerte, `CheckpointSystem` y `RespawnCoordinator` con UniTask `[COMPLETADA]`
- [x] **Fase 12:** Campaña Jugable Activa (`Room_1` a `Room_5` + `Victory.unity`) `[COMPLETADA]`
- [x] **Fase 13:** Comedia Física (`TumbleController`), Impactos y Jugo con DOTween `[COMPLETADA]`
- [x] **Fase 14:** Animación Procedural Bézier (`LegsSplineHoseAnimator` y `TorsoProceduralArms`) `[COMPLETADA]`
- [x] **Fase 15:** Empaquetado Binario `IPacked` (`QuantizedPacking`), Analizadores Roslyn y Unit Tests `[COMPLETADA]`

## 🎮 Dashboard de UI, Modos, Lobby y Accesibilidad

- [x] **UI Fase 1:** Infraestructura desacoplada (`LobbyService` C# puro + `LobbyNetworkController`) `[COMPLETADA]`
- [x] **UI Fase 2:** Menú Principal con **Modo Local**, **Host Online (`TPOB-XXXX`)** y **Unirse a Sala** `[COMPLETADA]`
- [x] **UI Fase 3:** Lobby con selección exclusiva, **Swap de Roles** y selector de sala `[COMPLETADA]`
- [x] **UI Fase 4:** Menú de Pausa sincronizado en red (`_isGamePaused`) + **Swap de Roles In-Game** `[COMPLETADA]`
- [x] **UI Fase 5:** Localización dinámica **ES/EN** (`LocalizationService`), **Input Rebinding** (`InputRebindRowUI`), `UIButtonPolish`, `UIInputModuleFixer` y escena `Victory.unity` `[COMPLETADA]`

## 🌐 Optimizaciones de Ingeniería Online Implementadas (Ver `Docs/11_Plan_Maestro_y_Guia_Online.md`)

- [x] **Online P0:** Aislamiento del cliente local del Host con `CompositeTransport` + `LocalTransport` (`0 ms`), `Application.runInBackground = true` permanente y auto-región real por mejor ping `[COMPLETADA]`
- [x] **Online P1:** Alineación de `NetworkManager._tickRate` a `50 Hz` (`1:1` con `Fixed Timestep = 0.02s`) y *Fast-Path* en `Update()` para acciones discretas (`Jump`, `Kick`, `Grab`, `Throw`, `Interact`) `[COMPLETADA]`
- [x] **Online P2:** `RigidbodyInterpolation.Interpolate` condicional en servidor/local, `ContinuousDynamic` en cuerpos rápidos y eliminación de peleas de rotación con `NetworkTransform` `[COMPLETADA]`
- [x] **Online P3:** Telemetría `P2P Directo` / `Relay` / `LAN UDP` + `RTT ms` en `PerformanceMonitor` (`F3`) y `ConnectionHUD` (`F10`) `[COMPLETADA]`

---

## 🏛️ Resumen de Salas en Build Actual

| Escena | Rol en Campaña | Mecanismos Protagonistas |
| :--- | :--- | :--- |
| `Boot.unity` | Arranque, Menú Principal y Lobby | `GameLifetimeScope`, `NetworkManager` (`PurrTransport`), Opciones, Idioma y Controles. |
| `Room_1.unity` | Sala 1 — Despertar y Catapulta | `CatapultMechanism`, `LeverSwitch`, `TargetButton`, `SlidingDoor` (×2). |
| `Room_2.unity` | Sala 2 — Tracción Magnética | `HeavyMagneticDoor`, `BreakableWall`, `PushableBox` (×2). |
| `Room_3.unity` | Sala 3 — Sincronía de Pesos | `WeightPlatform` (×3), `GrabbableBox` (×3), `BreakableWall`, `SlidingDoor` (×3). |
| `Room_4.unity` | Sala 4 — Paredes Imantadas | `MagneticWall` (×2), `MagneticKey`, `PuzzleSocket`, `WeightPlatform`, `BreakableWall`. |
| `Room_5.unity` | Sala 5 — Circuito Multi-Muro | `MagneticWall` (×8), `MagneticKey` (×2), `PuzzleSocket` (×2), `WeightPlatform`, `SlidingDoor` (×3). |
| `Victory.unity` | Cierre de Campaña | `VictoryPresenter`, celebración y regreso limpio a `Boot.unity`. |
