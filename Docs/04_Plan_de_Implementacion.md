---
title: Two Pilots, One Robot - Plan de Implementación por Fases (Producción)
tags:
  - roadmap
  - implementation
  - purrnet
  - vcontainer
  - unitask
  - cinemachine
  - dotween
  - tri-inspector
created: 2026-09-16
updated: 2026-11-24
---

# 🚀 Plan de Implementación de Producción: Two Pilots, One Robot (TPOB)

Este documento registra el roadmap completo de ingeniería ejecutado en **Two Pilots, One Robot (TPOB)** sobre **Unity 6000.3.7f1 (URP)**, abarcando las 14 fases fundacionales más las 4 fases de expansión técnica y jugable posteriores (**Modo Local**, **PurrTransport P2P/Relay**, **Swap de Roles**, **Animación Procedural Bézier**, **Catapulta y Magnetismo Avanzado**, **Bit-Packing `IPacked`**, **Analizadores Roslyn** y **Unit Tests**).

---

## 📋 Resumen Ejecutivo del Roadmap

| Fase | Título | Stack / Addons Protagonistas | Estado |
| :---: | :--- | :--- | :---: |
| **01** | Infraestructura Core, Asmdefs y PurrNet Setup | PurrNet, VContainer, Tri-Inspector | `[COMPLETADA]` |
| **02** | Capa Global: `GameManager` y `LevelManager` | VContainer, UniTask, PurrNet SceneModule | `[COMPLETADA]` |
| **03** | Capa de Sala: `RoomController` y State Pattern | VContainer, PurrNet `SyncVar`, Tri-Inspector | `[COMPLETADA]` |
| **04** | Jugador 1: Locomoción y Habilidades (**Piernas**) | InputSystem, PurrNet `ITick`, PhysX | `[COMPLETADA]` |
| **05** | Jugador 2: Manipulación y Habilidades (**Torso**) | InputSystem, PurrNet `ITick`, DOTween | `[COMPLETADA]` |
| **06** | Sistema de Comandos (Command Pattern) | C# Structs (`IPacked`), `CommandInvoker` | `[COMPLETADA]` |
| **07** | Fusión y Separación del Robot | `RobotCoordinator`, `IRobotStrategy`, Cinemachine 3.x | `[COMPLETADA]` |
| **08** | Cámara Cinemachine 3.x Adaptativa y Visibilidad | `CinemachineTargetGroup`, `WallTransparency`, X-Ray | `[COMPLETADA]` |
| **09** | Bus de Eventos Desacoplado (Observer Pattern) | VContainer, `GameEventBus`, `NetworkEventRelay` | `[COMPLETADA]` |
| **10** | Composite Pattern y Mecanismos de Puzzle | `ConditionBase`, DOTween, Tri-Inspector | `[COMPLETADA]` |
| **11** | Ciclo de Muerte, Checkpoints y Respawn | UniTask, `KillVolume`, `RespawnCoordinator` | `[COMPLETADA]` |
| **12** | Producción de Salas Jugables (`Room_1`–`Room_5` + `Victory`) | Level Builders, Cinemachine, PurrNet | `[COMPLETADA]` |
| **13** | Comedia Física, Tumble y Jugo Audiovisual | `TumbleController`, DOTween, `AudioService` Pool | `[COMPLETADA]` |
| **14** | Optimización Zero-GC, Simulación de Red y Build | `NetworkSimulationController`, `ZeroGCAuditor` | `[COMPLETADA]` |
| **15** | Modo Local, Salas por Código, Swap de Roles, Idioma y Rebind | `PurrTransport`, `LocalizationService`, `SettingsService` | `[COMPLETADA]` |
| **16** | Animación Procedural Bézier (Piernas y Brazos Articulados) | `LegsSplineHoseAnimator`, `TorsoProceduralArms` | `[COMPLETADA]` |
| **17** | Mecánicas Avanzadas: Catapulta, Paredes/Puertas Magnéticas y Patada Cargada | `CatapultMechanism`, `MagneticWall`, `HeavyMagneticDoor` | `[COMPLETADA]` |
| **18** | Auditoría Arquitectónica, `IPacked` Bit-Packing, Roslyn y Unit Tests | `QuantizedPacking`, `AGY0001`–`AGY0031`, NUnit EditMode | `[COMPLETADA]` |

---

## 🛠️ Desglose Detallado por Fase

### 🔹 Fase 1: Infraestructura Core, Asmdefs e Integración de PurrNet `[COMPLETADA]`
* **Ensamblados:** Grafo acíclico `.asmdef` (`Game.Core`, `Game.Network`, `Game.Gameplay`, `Game.Editor`, `Game.Editor.Tests`).
* **Scripts Clave:** `Bootstrapper.cs`, `GameLifetimeScope.cs`, `NetworkService.cs` (`INetworkService`).

### 🔹 Fase 2: Capa Global — `GameManager` y `LevelManager` `[COMPLETADA]`
* **Integración:** Carga asíncrona de escenas con `UniTask`, soportando `networkManager.sceneModule.LoadSceneAsync(...)` en sesiones online y `SceneManager.LoadSceneAsync(...)` en **Modo Local** (`IsLocalMode`).
* **Scripts Clave:** `GameManager.cs`, `LevelManager.cs`, `GameState.cs`.

### 🔹 Fase 3: Capa de Sala — `RoomController` y State Pattern `[COMPLETADA]`
* **Integración:** `RoomLifetimeScope` heredando de `GameLifetimeScope` y replicación de ciclo de vida con `SyncVar<RoomState>`.
* **Scripts Clave:** `RoomLifetimeScope.cs`, `RoomController.cs`, `SpawnPoint.cs`, `SpawnPointManager.cs`, `TPOBPlayerSpawner.cs`.

### 🔹 Fase 4: Jugador 1 — Locomoción y Habilidades (Piernas) `[COMPLETADA]`
* **Integración:** Muestreo con el nuevo Input System, envío en `ITick.OnTick` mediante structs `IPacked` (`LegsInputData`), `Rigidbody` autoritativo en servidor (`isKinematic = !isServer`) + `NetworkTransform` y chequeo de suelo `RaycastNonAlloc`.
* **Scripts Clave:** `LegsInputReader.cs`, `LegsController.cs`, `KickTrajectoryVisualizer.cs`, `KickChargeFlash.cs`.

### 🔹 Fase 5: Jugador 2 — Manipulación y Habilidades (Torso) `[COMPLETADA]`
* **Integración:** Apuntado 360°, gateo cuando está separado, agarre en `HoldSocket` (`OverlapCapsuleNonAlloc` / `OverlapSphereNonAlloc`), lanzamiento parabólico y rayo magnético (`MagneticBeamVisualizer`).
* **Scripts Clave:** `TorsoInputReader.cs`, `TorsoController.cs`.

### 🔹 Fase 6: Sistema de Comandos (Command Pattern) `[COMPLETADA]`
* **Scripts Clave:** `IPlayerCommand.cs`, `CommandInvoker.cs`, `PlayerCommandPacket.cs` (`IPacked`), `MoveCommand.cs`, `JumpCommand.cs`, `KickCommand.cs`, `GrabCommand.cs`, `ThrowCommand.cs`, `ClimbCommand.cs`, `FuseCommand.cs`, `SeparateCommand.cs`.

### 🔹 Fase 7: Fusión y Separación del Robot `[COMPLETADA]`
* **Integración:** Validación por `.sqrMagnitude` en servidor, apagado de `_networkTransform` en el Torso acoplado, sincronización de rotación por `SyncVar<Quaternion> _syncedFusedRotation` y suma de masa en Piernas.
* **Scripts Clave:** `RobotCoordinator.cs`, `IRobotStrategy.cs`, `FusionStrategy.cs`, `SeparationStrategy.cs`, `FusionSocket.cs`.

### 🔹 Fase 8: Cámara Cinemachine 3.x y Visibilidad Isométrica `[COMPLETADA]`
* **Scripts Clave:** `CameraController.cs`, `WallTransparencyCoordinator.cs`, `PlayerXRaySilhouette.cs`.

### 🔹 Fase 9: Bus de Eventos y Audio en Red `[COMPLETADA]`
* **Scripts Clave:** `GameEventBus.cs`, `NetworkEventRelay.cs`, `AudioService.cs` (`ObjectPool<AudioSource>`), `ProceduralAudioSynthesizer.cs`, `NetworkAudioRelay.cs` (`NetworkAudioPayload`).

### 🔹 Fase 10: Composite Pattern y Mecanismos de Puzzle `[COMPLETADA]`
* **Scripts Clave:** `RoomCompletion.cs`, `ConditionBase.cs` (`AndCondition`, `OrCondition`, `TimedMechanismCondition`, `MechanismCondition`, `SocketCondition`, `ZoneTriggerCondition`), `RoomExitTrigger.cs`, `GrabbableObject.cs`, `PushableBox.cs`, `BreakableWall.cs`, `TargetButton.cs`, `MagneticKey.cs`, `PuzzleSocket.cs`, `LeverMechanism.cs`, `WeightPlatform.cs`, `SlidingDoor.cs`, `SeeSawPlatform.cs`.

### 🔹 Fase 11: Ciclo de Muerte, Checkpoints y Respawn `[COMPLETADA]`
* **Scripts Clave:** `PlayerDeathHandler.cs`, `CheckpointSystem.cs`, `Checkpoint.cs`, `KillVolume.cs`, `RespawnCoordinator.cs`.

### 🔹 Fase 12: Producción de Salas Jugables (`Room_1`–`Room_5` + `Victory`) `[COMPLETADA]`
* **Contenido Activo en Build Settings:** `Boot.unity`, `Room_1.unity` a `Room_5.unity` con dificultad progresiva e integración de todos los mecanismos, cerrando en `Victory.unity` (conservando el diseño conceptual de Salas 6–10 en [[01_GDD]]).

### 🔹 Fase 13 y 14: Comedia Física, Simulación de Red y Tooling `[COMPLETADA]`
* **Scripts Clave:** `TumbleController.cs`, `ImpactFeedbackSystem.cs`, `PhysicsMaterialFactory.cs`, `NetworkSimulationController.cs`, `PerformanceMonitor.cs`, `ConnectionHUD.cs`, `ZeroGCAuditor.cs`, `StandaloneBuildHelper.cs`.

### 🔹 Fase 15: Modo Local, PurrTransport, Swap de Roles, Localización y Rebinding `[COMPLETADA]`
* **Entregables:** Jugar de a 2 en una misma PC (`IsLocalMode`), salas online por código `TPOB-XXXX` con NAT Punchthrough P2P + Relay (`PurrTransport`), intercambio de roles en Lobby y Pausa (`SwapRolesOnServer`), pausa sincronizada (`_isGamePaused`), `LocalizationService` (ES/EN) e `InputRebindRowUI`.

### 🔹 Fase 16: Animación Procedural Analítica Bézier `[COMPLETADA]`
* **Entregables:** `LegsSplineHoseAnimator.cs` (4 patas manguera de 13 huesos con carriles sin cruce) y `TorsoProceduralArms.cs` (brazos de 8 huesos + 3 dedos articulados por mano + gateo procedural). Ver [[07_Animacion_Procedural_Piernas_Plan_de_Implementacion]].

### 🔹 Fase 17: Catapulta Cooperativa, Magnetismo Pesado y Patada Cargada `[COMPLETADA]`
* **Entregables:** `CatapultMechanism.cs` + `CatapultTrajectoryVisualizer.cs`, `MagneticWall.cs` + `MagneticBootsVisuals.cs`, `HeavyMagneticDoor.cs` y patada con carga progresiva.

### 🔹 Fase 18: Auditoría Arquitectónica, Bit-Packing `IPacked`, Roslyn y Unit Tests `[COMPLETADA]`
* **Entregables:** Serialización manual `IPacked` + `QuantizedPacking.cs` + `GamePackerInitializer.cs`, despliegue de analizadores Roslyn (`AGY0001`–`AGY0031`, `UNT0002`–`UNT0046`), suite **EditMode Unit Tests** y hoja de ruta de optimización online en [[11_Plan_Maestro_y_Guia_Online]].
