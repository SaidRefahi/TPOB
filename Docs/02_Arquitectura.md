---
title: Two Pilots, One Robot - Informe de Arquitectura de Software
tags:
  - architecture
  - purrnet
  - vcontainer
  - unitask
  - cinemachine
  - solid
  - zerogc
created: 2026-09-16
updated: 2026-11-24
---

# 🏛️ Informe de Arquitectura de Software: Two Pilots, One Robot (TPOB)

Este documento define la arquitectura técnica actual del proyecto en **Unity 6000.3.7f1 (URP)**, diseñada bajo principios estrictos de **Zero-GC en rutas calientes**, grafo acíclico de ensamblados (`.asmdef`), inversión de dependencias y serialización determinista, integrando **PurrNet**, **VContainer**, **UniTask**, **Cinemachine 3.x**, **DOTween** y **Tri-Inspector**.

---

## 🌐 1. Topología de Red y Física Autoritativa con PurrNet

TPOB opera bajo un modelo **Listen Server Autoritativo con Simulación Física Centralizada** (más un **Modo Local** offline que reutiliza exactamente la misma lógica mediante `bool isSimulated = !isSpawned || isServer`).

```text
       CLIENTE REMOTO (Owner)                  HOST / SERVIDOR PURRNET
   ┌───────────────────────────┐            ┌───────────────────────────┐
   │ UnityEngine.InputSystem   │            │ Recibe RPCs + Valida Seq  │
   │  ↳ Muestreo en Update()   │            │  ↳ FixedUpdate PhysX      │
   │  ↳ ITick.OnTick()         │            │  ↳ Evalua Puzzles/Agarre  │
   └─────────────┬─────────────┘            └─────────────┬─────────────┘
                 │ IPacked + QuantizedPacking             │
                 │ • Continuo: Channel.Unreliable         │
                 │ • Discreto: Channel.ReliableOrdered    │
                 └───────────────────►────────────────────┘
                                                          │
                                                          ▼
                                        ┌───────────────────────────────────┐
                                        │ NetworkTransform + SyncVar<T>     │
                                        │ + ObserversRpc (Payloads IPacked) │
                                        └─────────────────┬─────────────────┘
                                                          ▼
                                        ┌───────────────────────────────────┐
                                        │ Cliente Remoto: Interpolacion     │
                                        │ (Rigidbody.isKinematic = true)    │
                                        │ + Spline IK Procedural Local      │
                                        └───────────────────────────────────┘
```

### Reglas de Implementación en Red Actuales:
1. **Transporte (`PurrTransport` P2P + Relay):**
   * `NetworkService` gestiona salas por código (`TPOB-XXXX`) sobre `PurrTransport` con `attemptDirectConnection = true` (NAT Punchthrough UDP directo entre PCs y fallback automático a Relay si el firewall lo impide). Ver detalle completo en [[10_Sistema_Online_y_Arquitectura_de_Red]] y plan de optimización en [[11_Plan_Maestro_y_Guia_Online]].
2. **Empaquetado Binario Manual (`IPacked` + `QuantizedPacking`):**
   * Todos los paquetes de red (`LegsInputData`, `TorsoInputData`, `PlayerCommandPacket`, `NetworkAudioPayload`, `LobbyStatePacket`, `KickEffectPayload`, `KickImpactPayload`, `QuantizedPositionPayload`) implementan `IPacked` manualmente y se registran en `GamePackerInitializer`, eliminando reflexión y reduciendo cada input a **3–5 bytes**.
   * Control de orden mediante número de secuencia circular de 8 bits (`Sequence`) y redundancia de parada (`IdleStopRedundancyTicks = 3`).
3. **Sin `NetworkRigidbody` — `NetworkTransform` + `Rigidbody` Cinemático en Clientes:**
   * En clientes remotos (`!isServer`), todo `Rigidbody` se marca `isKinematic = true`.
   * La posición y rotación se replican mediante `NetworkTransform`.
4. **Fusión y Swap de Roles en Servidor:**
   * Al fusionarse (`FusionStrategy`), el servidor apaga `_networkTransform.enabled = false` en el Torso, lo emparenta al `FusionSocket` de Piernas, suma su masa y replica el giro superior mediante `SyncVar<Quaternion> _syncedFusedRotation`.
   * `TPOBPlayerSpawner.SwapRolesOnServer()` permite intercambiar la propiedad (`GiveOwnership`) de **Piernas** y **Torso** en caliente tanto en el Lobby como desde el menú de Pausa, reseteando colas en `OnOwnerChanged`.

---

## 💉 2. Inyección de Dependencias con VContainer y Ensamblados (`.asmdef`)

El código se divide en capas estrictas sin dependencias circulares:
* **`Game.Core`:** Interfaces, structs `IPacked`, `QuantizedPacking`, `GamePackerInitializer`, comandos puros, eventos, `AudioService`, `SettingsService` y `LocalizationService`.
* **`Game.Network`:** `GameLifetimeScope`, `RoomLifetimeScope`, `NetworkService`, `LevelManager`, `LobbyService`, `LobbyNetworkController`, `PlayerRegistry`, `NetworkEventRelay`, `NetworkAudioRelay` y `NetworkPrefabInjector`.
* **`Game.Gameplay`:** `LegsController`, `TorsoController`, `LegsSplineHoseAnimator`, `TorsoProceduralArms`, `RobotCoordinator`, interactuables, condiciones `Composite` y presentadores MVP de UI.
* **`Game.Editor` / `Game.Editor.Tests`:** Constructores procedurales de salas/UI, auditores, ciclo de vida de PlayMode y suite de **Unit Tests EditMode**.

```text
                       ┌──────────────────────────────────────┐
                       │          GameLifetimeScope           │  (Root Scope - DontDestroyOnLoad)
                       │  • IGameEventBus / IGameManager      │
                       │  • INetworkService / ILobbyService   │
                       │  • IPlayerRegistry / ILevelManager   │
                       │  • IAudioService / ISettingsService  │
                       └──────────────────┬───────────────────┘
                                          │
                                          ▼ (Parent Scope Inheritance)
                       ┌──────────────────────────────────────┐
                       │          RoomLifetimeScope           │  (Scene Scope - Room_1..Room_5)
                       │  • IRoomController / IRobotCoordinator│
                       │  • ICheckpointSystem / IRespawnCoord │
                       │  • TPOBPlayerSpawner                 │
                       │  • INetworkPrefabInjector            │
                       └──────────────────────────────────────┘
```

### Separación Dominio Persistente vs. Red Volátil:
* `LobbyService` (C# puro en `GameLifetimeScope`) sobrevive desconexiones; `LobbyNetworkController` (`NetworkBehaviour` efímero) se enlaza en `OnSpawned()` y se desenlaza en `OnDespawned()`.
* En clientes remotos, donde PurrNet instancia prefabs fuera del contenedor IoC, los `NetworkBehaviour` invocan `NetworkPrefabInjector.TryInjectFromActiveScope(gameObject)` en `OnSpawned()`.

---

## ⚡ 3. Asincronismo Zero-GC con UniTask

Se prohíben las corrutinas `IEnumerator` en favor de **UniTask**:
* **Carga de Escenas (`LevelManager`):** Soporta tanto transición sincronizada por `networkManager.sceneModule.LoadSceneAsync(...)` en Online como `SceneManager.LoadSceneAsync(...)` en **Modo Local** (`IsLocalMode`).
* **Respawn y Transiciones (`RespawnCoordinator`):** Uso de `UniTask.Delay` vinculado a `CancellationToken` de destrucción para evitar referencias colgantes al cambiar de sala.

---

## 🎥 4. Cámara Cinemachine 3.x y Legibilidad Espacial

1. **`CinemachineTargetGroup` Adaptativo:** En Separación encuadra a ambos pilotos; en Fusión concentra el peso en el robot unificado.
2. **`CinemachineImpulseSource`:** Sacudidas físicas en patadas cargadas, impactos de catapulta, demolición de muros y acople de fusión.
3. **Visibilidad Garantizada tras Obstáculos:**
   * `WallTransparencyCoordinator`: atenúa dinámicamente muros que ocluyen la línea de visión cámara-jugador.
   * `PlayerXRaySilhouette`: renderiza siluetas diferenciadas por color (cian para Piernas, naranja para Torso) mediante `RaycastNonAlloc` temporizado cuando quedan detrás de geometría.

---

## 🦿 5. Animación Procedural Analítica y Juicing con DOTween

* **Curvas Bézier Cúbicas (`LegsSplineHoseAnimator` & `TorsoProceduralArms`):** Resuelven en `LateUpdate` los 52 huesos de las 4 patas tipo manguera y los brazos/dedos articulados del Torso en $O(1)$ con **0 B GC Alloc** y **0 bytes/s de ancho de banda óseo** (calculado localmente en cada par a partir del movimiento sincronizado).
* **DOTween & Feedback:** Hundimiento elástico de `TargetButton` / `WeightPlatform`, apertura de `SlidingDoor`, rayo tractor (`MagneticBeamVisualizer`), arco de patada (`KickTrajectoryVisualizer`), arco de catapulta (`CatapultTrajectoryVisualizer`) y pulido de botones UI (`UIButtonPolish`).

---

## 🌍 6. Localización, Input Rebinding y Persistencia

* **`LocalizationService`:** Diccionario en memoria con cambio instantáneo **Español / Inglés** notificado por evento `OnLanguageChanged`.
* **`SettingsService` + `InputRebindRowUI`:** Persistencia de audio, video, sensibilidad y overrides JSON de `InputActionAsset` para teclado y gamepad, acompañado de `UIInputModuleFixer` para evitar duplicación de `EventSystem`.

---

## 🧩 7. Patrones de Diseño en Runtime

Documentados en profundidad con UML en [[08_Patrones_de_Diseno_Gameplay]]:
1. **Strategy:** `IRobotStrategy` (`FusionStrategy` / `SeparationStrategy`).
2. **Command:** `IPlayerCommand` + `CommandInvoker` + `PlayerCommandPacket` (`IPacked`).
3. **Mediator:** `RobotCoordinator` y `RespawnCoordinator`.
4. **Factory:** `TPOBPlayerSpawner` (online y local).
5. **Observer (Red & Local):** `[ObserversRpc]` con structs cuantizados + `GameEventBus`.
6. **Composite:** `ConditionBase` (`AndCondition`, `OrCondition`, `TimedMechanismCondition`, `MechanismCondition`, `SocketCondition`, `ZoneTriggerCondition`) evaluado por `RoomCompletion`.
7. **State:** `RoomController` (`SyncVar<RoomState>`).
8. **Component:** Composición plana cumpliendo `AGY0001` (herencia máxima de 1 nivel).
9. **Builder:** `IContainerBuilder` en `GameLifetimeScope` / `RoomLifetimeScope`.

---

## 🛡️ 8. Analizadores Estáticos Roslyn y Suite de Unit Tests

Desplegados en `Assets/Analyzers/` con severidad `error` en `.editorconfig` (ver [[09_Auditoria_Arquitectura_y_UnitTests]]):
* **Microsoft.Unity.Analyzers:** `UNT0002` (`CompareTag`), `UNT0007`/`0008`/`0023` (null checks seguros de `UnityEngine.Object`), `UNT0028` (`Physics.*NonAlloc`), `UNT0041`/`0046` (hashes precalculados).
* **Antigravity.Unity.Analyzers:** `AGY0001` (herencia <= 1), `AGY0002` (`[SerializeField] private`), `AGY0003` (setters privados), `AGY0011`–`AGY0016` (cero LINQ, `GetComponent`, `new`, strings, boxing o lambdas en hot paths), `AGY0021` (handlers con nombre en `+=`), `AGY0031` (`.sqrMagnitude`).
* **EditMode Unit Tests (`Assets/_Project/Tests/Editor/`):** `CoreDomainUnitTests`, `NetworkServicesUnitTests`, `GameplayMechanicsUnitTests` y tests de ciclo de vida del Editor.
