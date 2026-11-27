---
title: Two Pilots, One Robot - Auditoría Arquitectónica, BitPacker y Unit Tests
tags:
  - architecture
  - audit
  - unittests
  - bitpacker
  - zerogc
  - tpob
created: 2026-11-17
updated: 2026-11-24
---

# 🛡️ Auditoría Arquitectónica, Empaquetado Bit-Packed y Suite de Unit Tests

Documento de certificación técnica del estado arquitectónico de **Two Pilots, One Robot (TPOB)** tras la remediación profunda de regresión en Codegen PurrNet (`IPacked`), validación mediante analizadores estáticos Roslyn (`AGY0001`–`AGY0031`, `UNT0002`–`UNT0046`), grafo semántico (`codebase-memory`) y suite **Unity Test Runner (EditMode)**.

---

## 📊 1. Estado de Salud Arquitectónica del Proyecto

| Métrica / Regla Arquitectónica | Estado | Resultado Verificado |
| :--- | :---: | :--- |
| **Compilación C# (`TPOB.sln`)** | ✅ `PASS` | `0 Errores` en todos los ensamblados (`Game.Core`, `Game.Network`, `Game.Gameplay`, `Game.Editor`, `Game.Editor.Tests`). |
| **Grafo Acíclico de Ensamblados (`.asmdef`)** | ✅ `PASS` | `0` llamadas inversas desde `Game.Core` hacia capas superiores; `0` llamadas desde `Game.Network` hacia `Game.Gameplay`. |
| **Serialización PurrNet (`IPacked` + Codegen)** | ✅ `PASS` | Structs `LegsInputData`, `TorsoInputData` y `PlayerCommandPacket` migrados a `IPacked` nativo; `QuantizedPacking` blindado contra captura de `Packer<Vector2>`; enums de dominio en **3 bits**. |
| **Profundidad de Herencia (`AGY0001`)** | ✅ `PASS` | `0` cadenas de herencia de dominio mayores a 1 nivel. |
| **Encapsulación (`AGY0002` / `AGY0003`)** | ✅ `PASS` | Campos serializados privados (`[SerializeField] private`) y propiedades de solo lectura. |
| **Zero-GC & Seguridad Unity (`AGY0011`–`AGY0016`)** | ✅ `PASS` | Cachés acotados en `TorsoController` con verificación *fake-null* (`IsUnityAlive`) y limpieza en `OnDisable`/`OnDestroy`; poda Zero-GC de colliders muertos en `RoomExitTrigger` y `ZoneTriggerCondition`. |
| **Optimizaciones CPU/GPU en Hot Paths** | ✅ `PASS` | Dirty-check de spline invalidado en `OnEnable`/`RestoreRestBones` (`SplineLeg`), bandera `_hasSentGlobals` en `WallTransparencyCoordinator`, limpieza en `OnDisable` (`PlayerXRaySilhouette`) y reacción inmediata de cámara (`TargetGroupCoordinator`). |
| **Integridad de Red & Roles (`SwapRoles`)** | ✅ `PASS` | `Sequence` modular de 8 bits contra reordenamiento `Unreliable`/`ReliableOrdered`, limpieza en `OnOwnerChanged`, revocación de ownership para `Observer`, y guardia de éxito en `LevelManager.LoadRoomAsync`. |
| **Unicidad de `EventSystem` & Regla 6.1** | ✅ `PASS` | Auto-bootstrap `AfterSceneLoad` con fallback para arranque directo en salas, y `SafeDestroyObject` con preservación de escena en `PauseMenuBuilder`. |
| **Suite de Pruebas Unitarias (EditMode)** | ✅ `PASS` | Suite ampliada y aislada (`PlayerPrefs` restaurados y sin mutar escenas abiertas del Editor). |

---

## 📦 2. Arquitectura de Empaquetado Bit-Packed (`IPacked` Nativo Cliente ➔ Host)

Todos los comandos e inputs del cliente implementan directamente **`PurrNet.Packing.IPacked`** delegando vectores direccionales en `QuantizedPacking` (normalización previa cuando `sqrMagnitude > 1f` para preservar el ángulo de apuntado con sensibilidad `> 1` sin afectar a `Packer<Vector2>`):

```mermaid
flowchart TD
    subgraph Comparativa["Comparativa de Payload en Red (Cliente ➔ Host)"]
        direction LR
        A1["PlayerCommandPacket<br/>Antes: 18 Bytes"] -->|"IPacked Condicional"| B1["Discretos: 1 Byte (8 bits)<br/>Move: 4 Bytes / Kick: 2 Bytes"]
        A2["LegsInputData<br/>Antes: 3 RPCs (~44 Bytes)"] -->|"IPacked + Sequence"| B2["Idle: 2 Bytes (12 bits)<br/>Move: 4 Bytes / Kick: 5 Bytes"]
        A3["TorsoInputData<br/>Antes: 2 RPCs (~24 Bytes)"] -->|"IPacked + Sequence"| B3["Idle: 2 Bytes (13 bits)<br/>Move + Aim activo: 6 Bytes (46 bits)"]
        A4["Enums (RoomState, PlayerRole,<br/>GameState, DeathCause)"] -->|"GamePackerInitializer"| B4["3 bits por enum (1 Byte en wire)"]
    end
```

### Anatomía Binaria de los Paquetes (`IPacked`)

1. **`LegsInputData` (12 a 36 bits = 2 a 5 Bytes)**:
   - `Bits 0..7`: `Sequence` (`byte`, ordenamiento modular `(sbyte)(incoming - last) > 0`).
   - `Bits 8..10`: `JumpTriggered`, `KickTriggered`, `SprintHeld`.
   - `Bit 11+`: `IsMoving` (`0` = `Vector2.zero`, o `1` + `16 bits` cuantizados).
   - *(Condicional si `KickTriggered == 1`)*: `8 bits` de `KickCharge` (`0..255`).
2. **`TorsoInputData` (13 a 46 bits = 2 a 6 Bytes)**:
   - `Bits 0..7`: `Sequence` (`byte`).
   - `Bits 8..11`: `GrabTriggered`, `ThrowTriggered`, `MagnetHeld`, `InteractTriggered`.
   - `MoveDirection`: `1 bit` (quieto) o `17 bits` (normalizado en `sqrMagnitude > 1`).
   - `AimDirection`: `1 bit` (neutro) o `17 bits` (preserva el ángulo exacto bajo sensibilidad `> 1`).

3. **Payloads Adicionales Cuantizados (`NetworkPayloads.cs`)**:
   - `NetworkAudioPayload`, `LobbyStatePacket`, `KickEffectPayload`, `KickImpactPayload` y `QuantizedPositionPayload` implementan `IPacked` manual (ángulos de 8 bits, vectores octaédricos, posiciones cuantizadas de 16 bits y enums de 3/5 bits en `GamePackerInitializer`).

---

## 🧪 3. Mapa de las Suites de Unit Tests (`Assets/_Project/Tests/Editor/`)

Además de las suites de ciclo de vida del Editor (`SelectionMementoUnitTests`, `HierarchyPathResolverTests`, `InspectorSanitizerTests`, `PlayModeObserverIntegrationTests`, `PlayModeTransitionE2ETests`), el dominio jugable y de red se certifica mediante:

```mermaid
flowchart LR
    subgraph Runner["Unity Test Runner (EditMode)"]
        direction TB
        S1["CoreDomainUnitTests.cs<br/>(12 Tests)"]
        S2["NetworkServicesUnitTests.cs<br/>(6 Tests)"]
        S3["GameplayMechanicsUnitTests.cs<br/>(7 Tests)"]
    end

    S1 --> C1["Packer&lt;T&gt; &amp; IPacked<br/>(Legs, Torso, CommandPacket, Enums 3-bit)"]
    S1 --> C2["Regresión PurrNet<br/>(Packer&lt;Vector2&gt; grande + Ángulo AimDirection)"]
    S1 --> C3["GameEventBus, Localization &amp; Settings<br/>(PlayerPrefs aislados en try/finally)"]

    S2 --> N1["GameManager &amp; LobbyService"]
    S2 --> N2["PlayerRegistry (SwapRoles &amp; Disconnect)"]

    S3 --> G1["Condition Tree &amp; TimedMechanismCondition<br/>(Sincronizado sostenido vs fuera de ventana)"]
    S3 --> G2["ZoneTriggerCondition &amp; CheckpointSystem<br/>(Idempotencia + poda de colliders desactivados)"]
    S3 --> G3["UIInputModuleFixer.DeduplicateEventSystems<br/>(Aislado sin alterar escena del Editor)"]
```

---

## 🔗 Enlaces Rápidos
- [[00_Index|⬅ Volver al Índice Principal]]
- [[02_Arquitectura|🏛️ Informe de Arquitectura de Software]]
- [[03_Diagramas|📊 Diagramas de Sistema]]
- [[10_Sistema_Online_y_Arquitectura_de_Red|🌐 Sistema Online y Arquitectura de Red]]
- [[11_Plan_Maestro_y_Guia_Online|🚀 Plan Maestro de Optimización Online e Invariantes]]
