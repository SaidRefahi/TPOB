---
title: Two Pilots, One Robot - Diagramas de Sistema
tags:
  - diagrams
  - mermaid
  - architecture
  - tpob
created: 2026-09-16
updated: 2026-11-24
---

# 📊 Diagramas de Sistema: Two Pilots, One Robot (TPOB)

Esta sección contiene los diagramas técnicos actualizados del proyecto expresados en **Mermaid**, alineados con las clases, interfaces y flujos reales del código fuente.

---

## 🏛️ 1. Diagrama de Clases Real (Jugadores, Coordinación e Interactuables)

```mermaid
classDiagram
    class IInteractableMechanism {
        <<interface>>
        +IsActivated : bool
        +Activate() void
        +Deactivate() void
    }
    class IGrabbable {
        <<interface>>
        +IsGrabbed : bool
        +OnGrabbed(holdSocket: Transform) void
        +OnReleased(releaseVelocity: Vector3) void
    }
    class IMagnetic {
        <<interface>>
        +AttractTowards(origin: Vector3, force: float) void
    }
    class IHeavyMagneticDraggable {
        <<interface>>
        +TryLockMagnet(operatorTorso: Transform) bool
        +ApplyMagneticPull(pullOrigin: Vector3, force: float) void
    }
    class IMagneticSurface {
        <<interface>>
        +GetAttractionNormal(position: Vector3) Vector3
    }
    class ICatapultMechanism {
        <<interface>>
        +CurrentTensionNormalized : float
        +TriggerLaunch() void
    }
    class ICatapultable {
        <<interface>>
        +LaunchFromCatapult(velocity: Vector3) void
    }
    class IKickable {
        <<interface>>
        +OnKicked(hitPoint: Vector3, direction: Vector3, force: float) void
    }

    class LegsController {
        -Rigidbody _rigidbody
        -LegsSplineHoseAnimator _splineAnimator
        +OnTick(delta: float) void
        +SetFused(isFused: bool, additionalMass: float) void
        +LaunchFromCatapult(velocity: Vector3) void
    }
    class TorsoController {
        -Rigidbody _rigidbody
        -TorsoProceduralArms _proceduralArms
        -SyncVar~Quaternion~ _syncedFusedRotation
        +OnTick(delta: float) void
        +SetFused(isFused: bool, initialRotation: Quaternion) void
    }
    class RobotCoordinator {
        -SyncVar~bool~ _isFused
        -SyncVar~bool~ _isGamePaused
        -IRobotStrategy _currentStrategy
        +RequestFusion() void
        +RequestSeparation() void
        +RegisterCatapult(catapult: ICatapultMechanism) void
    }
    class IRobotStrategy {
        <<interface>>
        +IsFused : bool
        +OnEnter(context: RobotContext) void
        +OnExit(context: RobotContext) void
    }
    class FusionStrategy
    class SeparationStrategy

    class GrabbableObject
    class PushableBox
    class MagneticKey
    class CatapultMechanism
    class HeavyMagneticDoor
    class MagneticWall
    class LeverMechanism
    class SlidingDoor
    class WeightPlatform
    class TargetButton
    class PuzzleSocket
    class BreakableWall
    class SeeSawPlatform

    IRobotStrategy <|.. FusionStrategy
    IRobotStrategy <|.. SeparationStrategy
    RobotCoordinator --> IRobotStrategy : delega estado
    RobotCoordinator --> LegsController : coordina
    RobotCoordinator --> TorsoController : coordina

    ICatapultable <|.. LegsController
    ICatapultable <|.. TorsoController
    IKickable <|.. TorsoController
    IKickable <|.. GrabbableObject
    IKickable <|.. BreakableWall
    IKickable <|.. TargetButton

    IGrabbable <|.. GrabbableObject
    IGrabbable <|.. CatapultMechanism
    ICatapultMechanism <|.. CatapultMechanism
    GrabbableObject <|-- PushableBox
    GrabbableObject <|-- MagneticKey
    IMagnetic <|.. MagneticKey
    IHeavyMagneticDraggable <|.. HeavyMagneticDoor
    IMagneticSurface <|.. MagneticWall

    IInteractableMechanism <|.. LeverMechanism
    IInteractableMechanism <|.. WeightPlatform
    IInteractableMechanism <|.. TargetButton
    IInteractableMechanism <|.. PuzzleSocket
    LeverMechanism ..> SlidingDoor : abre/cierra
    WeightPlatform ..> SlidingDoor : abre/cierra
```

---

## 🔁 2. Flujograma del Loop de Gameplay (Decision Loop)

```mermaid
flowchart TD
    Start(["Inicio de Sala (Room_1..Room_5)"]) --> Spawn["TPOBPlayerSpawner: Spawn Online o Modo Local"]
    Spawn --> Analyze{"Analizar Obstáculo de la Sala"}

    Analyze -->|"Masa Alta / Paredes Magnéticas / Catapulta"| OptFuse["Decisión: Fusionarse (R)"]
    Analyze -->|"Placas Distantes / Tareas Simultáneas"| OptSep["Decisión: Separarse (R)"]

    OptFuse --> FusedState["Robot Unificado (FusionStrategy)"]
    FusedState --> MoveRobot["Piernas: Locomoción, Salto, MagneticWall"]
    MoveRobot --> TorsoActionFused["Torso: Torreta 360°, Agarre, Imán o CatapultMechanism"]
    TorsoActionFused --> CheckPuzzleFused{"¿Condición Composite Cumplida?"}

    OptSep --> SepState["Entidades Independientes (SeparationStrategy)"]
    SepState --> P1Actions["Piernas: Sprint, Patada Cargada, PushableBox"]
    SepState --> P2Actions["Torso: Gateo, LeverMechanism, MagneticKey, HeavyMagneticDoor"]
    P1Actions --> SyncAction{"¿Acción Sincronizada?"}
    P2Actions --> SyncAction

    SyncAction -->|"Éxito"| CheckPuzzleSep{"¿Condición Composite Cumplida?"}
    SyncAction -->|"Caída en KillVolume"| RespawnDelay["RespawnCoordinator: Reaparición en Checkpoint (~1.5s)"]
    RespawnDelay --> Analyze

    CheckPuzzleFused -->|"No"| FusedState
    CheckPuzzleFused -->|"Sí"| DoorOpen["RoomCompletion: Abre SlidingDoor de Salida"]

    CheckPuzzleSep -->|"No"| SepState
    CheckPuzzleSep -->|"Sí"| DoorOpen

    DoorOpen --> ReachExit{"RoomExitTrigger: ¿Ambos Pilotos en Salida?"}
    ReachExit -->|"No"| WaitForPartner["Esperar al Compañero"]
    WaitForPartner --> ReachExit
    ReachExit -->|"Sí"| NextLevel["LevelManager: Siguiente Sala o Victory.unity"]
    NextLevel --> EndRoom(["Sala Superada"])
```

---

## 📡 3. Secuencia de Red: Fusión Autoritativa y Sincronización de Giro

```mermaid
sequenceDiagram
    autonumber
    actor C1 as "Cliente / Jugador Piernas"
    actor C2 as "Cliente / Jugador Torso"
    participant SRV as "Servidor PurrNet (RobotCoordinator)"
    participant CAM as "CameraController (Cinemachine 3.x)"

    Note over C1,C2: Cualquiera de los pilotos pulsa Fusionar (R)
    C2->>SRV: RequestFusionServerRpc()
    SRV->>SRV: Valida CanFuse() (sqrMagnitude <= fuseRadius^2)
    alt Distancia válida
        SRV->>SRV: _isFused.value = true -> ApplyStrategy(FusionStrategy)
        SRV->>SRV: Torso._networkTransform.enabled = false
        SRV->>SRV: Torso.SetParent(FusionSocket) + Suma masa a Piernas
        SRV-->>C1: SyncVar _isFused + OnFusedObserversRpc()
        SRV-->>C2: SyncVar _isFused + OnFusedObserversRpc()
        Note over C2,SRV: Torso apunta 360° -> SyncVar _syncedFusedRotation
        CAM->>CAM: Ajusta TargetGroup y Zoom de Fusión
    else Fuera de rango
        Note over SRV: Ignora solicitud sin alterar física
    end
```

---

## 🌐 4. Ciclo de Vida del Menú, Modo Local, Lobby y Swap de Roles

```mermaid
sequenceDiagram
    autonumber
    participant MM as "MainMenuPresenter"
    participant NS as "NetworkService (PurrTransport)"
    participant LS as "LobbyService (C# Puro)"
    participant LNC as "LobbyNetworkController (NetworkBehaviour)"
    participant SP as "TPOBPlayerSpawner"

    alt Modo Local (Sin Red)
        MM->>MM: GameManager.IsLocalMode = true
        MM->>SP: LevelManager.LoadRoomAsync(roomIndex)
        SP->>SP: Instancia LegsPlayer + TorsoPlayer locales
    else Modo Online (Código TPOB-XXXX)
        MM->>NS: StartHostWithRoom("TPOB-XXXX")
        NS->>LNC: Spawn(LobbyNetworkController)
        LNC->>LS: BindNetworkController(this)
        Note over MM,LNC: Cliente remoto ejecuta StartClientWithRoom("TPOB-XXXX")
        LNC-->>LS: BroadcastLobbyState(LobbyStatePacket IPacked)
        Note over LS,LNC: Selección exclusiva, SwapRoles() y Ready de ambos
        LNC->>SP: Host inicia sala -> Spawn y GiveOwnership por PlayerRole
        Note over SP: En Pausa In-Game también pueden ejecutar SwapRolesOnServer()
    end
```

---

## 🧱 5. Arquitectura de Capas y Ensamblados (`.asmdef` DAG)

```mermaid
flowchart TD
    subgraph TestsLayer["Capa de Verificación (EditMode)"]
        GT["Game.Editor.Tests.asmdef - CoreDomain / NetworkServices / GameplayMechanics / Lifecycle"]
    end

    subgraph EditorLayer["Capa de Herramientas (Editor Only)"]
        GE["Game.Editor.asmdef - Level Builders / ZeroGCAuditor / PlayMode Lifecycle"]
    end

    subgraph GameplayLayer["Capa de Ejecución y Mecánicas"]
        GG["Game.Gameplay.asmdef - Controllers / Procedural IK / Interactables / UI Presenters"]
    end

    subgraph NetworkLayer["Capa de Infraestructura de Red y Scopes"]
        GN["Game.Network.asmdef - Scopes / NetworkService / LevelManager / Lobby / Relays"]
    end

    subgraph CoreLayer["Capa de Dominio Puro y Contratos (Base)"]
        GC["Game.Core.asmdef - Interfaces / IPacked & QuantizedPacking / Commands / Localization / Settings"]
    end

    GT --> GE
    GT --> GG
    GT --> GN
    GT --> GC

    GE --> GG
    GE --> GN
    GE --> GC

    GG --> GN
    GG --> GC

    GN --> GC
```

---

## 📦 6. Pipeline de Compresión Bit-Packed (`IPacked` + `ITick`)

```mermaid
flowchart LR
    subgraph Client["Cliente Owner (LegsController / TorsoController)"]
        IN["Update(): Muestrea InputReader y acumula triggers"]
        TK["OnTick(): Construye LegsInputData / TorsoInputData"]
        CH{"¿HasDiscreteActions?"}
        CONT{"¿Input Continuo Activo o Redundancia Parada (3 ticks)?"}
    end

    subgraph Packer["Serialización Manual IPacked (QuantizedPacking)"]
        SEQ["Sequence Circular (8 bits)"]
        BITS["Flags Booleanos (1 bit c/u) + Vectores/Ángulos Cuantizados"]
    end

    subgraph Server["Servidor Autoritativo (Host)"]
        REL["SendReliableInputServerRpc (ReliableOrdered)"]
        UNR["SendInputServerRpc (Unreliable)"]
        SIM["Valida Sequence -> ProcessInput -> FixedUpdate PhysX"]
    end

    IN --> TK --> CH
    CH -->|"Sí (Jump / Kick / Grab / Throw / Interact)"| SEQ
    CH -->|"No"| CONT
    CONT -->|"Sí"| SEQ
    CONT -->|"No (En reposo)"| IDLE(["0 Bytes Enviados"])

    SEQ --> BITS
    BITS -->|"Acción Discreta"| REL --> SIM
    BITS -->|"Continuo / Parada"| UNR --> SIM
```

---

## 💉 7. Inyección de Dependencias y Ciclo de Vida de Escenas

```mermaid
flowchart TB
    subgraph RootScope["GameLifetimeScope (Boot.unity - DontDestroyOnLoad)"]
        EB["GameEventBus : IGameEventBus"]
        GM["GameManager : IGameManager (IsLocalMode)"]
        NS["NetworkService : INetworkService"]
        PR["PlayerRegistry : IPlayerRegistry"]
        LS["LobbyService : ILobbyService"]
        LM["LevelManager : ILevelManager"]
        AU["AudioService : IAudioService"]
        SS["SettingsService : ISettingsService"]
    end

    subgraph SceneScope["RoomLifetimeScope (Por Sala: Room_1..Room_5)"]
        RC["RoomController : IRoomController"]
        RB["RobotCoordinator : IRobotCoordinator"]
        CC["CameraController : ICameraCoordinator"]
        CS["CheckpointSystem : ICheckpointSystem"]
        RP["RespawnCoordinator : IRespawnCoordinator"]
        NR["NetworkEventRelay / NetworkAudioRelay"]
        PI["NetworkPrefabInjector : INetworkPrefabInjector"]
        SP["TPOBPlayerSpawner"]
    end

    RootScope ==>|"Parent Scope Inheritance"| SceneScope
    SP -->|"InstantiateAndInject / TryInjectFromActiveScope"| PI
    PR -->|"SwapRolesOnServer()"| SP
```

---

## 🧩 8. Árbol Composite de Condiciones de Sala y Salida Cooperativa

```mermaid
classDiagram
    class ConditionBase {
        <<abstract>>
        +IsSatisfied : bool
        +OnConditionChanged : event Action~bool~
    }
    class AndCondition {
        -ConditionBase[] _conditions
    }
    class OrCondition {
        -ConditionBase[] _conditions
    }
    class TimedMechanismCondition {
        -ConditionBase[] _conditions
        -float _timeWindow
    }
    class MechanismCondition {
        -IInteractableMechanism _mechanism
        -bool _requiredState
    }
    class SocketCondition {
        -PuzzleSocket _socket
    }
    class ZoneTriggerCondition {
        -int _requiredCount
    }
    class RoomCompletion {
        -ConditionBase _rootCondition
        -SlidingDoor _exitDoor
        +EvaluateConditions() void
    }
    class RoomExitTrigger {
        +CheckAdvanceCondition() void
    }

    ConditionBase <|-- AndCondition
    ConditionBase <|-- OrCondition
    ConditionBase <|-- TimedMechanismCondition
    ConditionBase <|-- MechanismCondition
    ConditionBase <|-- SocketCondition
    ConditionBase <|-- ZoneTriggerCondition

    RoomCompletion --> ConditionBase : evalúa raíz
    RoomCompletion --> RoomExitTrigger : habilita avance
```
