---
title: Two Pilots, One Robot - Sistema Online y Arquitectura de Red
tags:
  - networking
  - purrnet
  - architecture
  - online
  - tpob
created: 2026-11-24
updated: 2026-11-24
status: Implementado
---

# 🌐 Sistema Online y Arquitectura de Red (TPOB)

Este documento explica en detalle cómo funciona el modo online de **Two Pilots, One Robot (TPOB)**, aclarando qué ejecuta cada PC, qué papel cumplen los servidores de **PurrNet**, cómo se conectan los jugadores con código de sala y cómo se sincroniza el gameplay.

---

## 🎯 Respuesta Rápida: ¿Usamos un servidor de PurrNet o cada PC hostea su server?

**Usamos un modelo híbrido: Listen Server (la PC del Host corre el servidor del juego) apoyado por los servidores de descubrimiento y relay de PurrNet (`PurrTransport`).**

| Componente | ¿Dónde corre? | Responsabilidad exacta |
| :--- | :--- | :--- |
| **Servidor del Juego (Autoritativo)** | **PC del Jugador 1 (Host)** | Simula Unity, física (`Rigidbody`), puzzles, salas (`LevelManager`), roles y valida todas las acciones. |
| **Master Server de PurrNet** | `https://purrtransport.purrservers.com/` | Registra el código de sala (`TPOB-XXXX`), conecta al Cliente con la sala y coordina NAT Punchthrough. **Nunca ejecuta el juego.** |
| **Servidor Relay de PurrNet** | `purrtransport-brazil.purrservers.com` (región `brazil`) | Actúa como puente/repetidor de paquetes UDP **solo si falla la conexión directa P2P** entre las PCs. **No corre lógica ni física.** |
| **Cliente Remoto** | **PC del Jugador 2 (Cliente)** | Captura sus inputs, los envía al Host a 20 Hz y renderiza el estado replicado (`NetworkTransform`, `SyncVar`, RPCs). |

> [!IMPORTANT]
> **PurrNet NO hostea el servidor de tu juego.** Quien crea la sala (**Host**) levanta el servidor en su propia PC (`StartServer()` + `StartClient()`). El servidor de PurrNet solo sirve para que los dos jugadores puedan encontrarse usando un código (`TPOB-1234`) sin abrir puertos en el router ni compartir IPs.

---

## 🗺️ Diagrama de Topología Real (P2P Directo vs. Relay Fallback)

```mermaid
flowchart LR
    subgraph PC1["PC Jugador 1 (Host / Listen Server)"]
        H_SRV["PurrNet Server (Autoritativo)<br/>Fisica + Logica + LevelManager"]
        H_CLI["Cliente Local del Host"]
        H_CLI <--> H_SRV
    end

    subgraph PURR["Infraestructura PurrNet (Solo Señalizacion / Puente)"]
        MS["Master Server<br/>purrtransport.purrservers.com"]
        RL["Relay Regional (Brazil)<br/>purrtransport-brazil.purrservers.com"]
    end

    subgraph PC2["PC Jugador 2 (Cliente Remoto)"]
        C_CLI["PurrNet Client<br/>Envia Inputs / Recibe Estado"]
    end

    H_SRV -. "1. Alloc(TPOB-XXXX)" .-> MS
    C_CLI -. "2. Join(TPOB-XXXX)" .-> MS
    MS -. "3. NAT Punchthrough (UDP)" .-> H_SRV
    MS -. "3. NAT Punchthrough (UDP)" .-> C_CLI

    H_SRV <== "Ruta A (Preferida): P2P Directo UDP" ==> C_CLI
    H_SRV -. "Ruta B (Fallback si NAT falla): Relay UDP" .- RL
    RL -. "Reenvio ciego de paquetes" .- C_CLI
```

---

## ⚙️ Configuración Actual en el Proyecto

Los valores activos verificados en [Boot.unity](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Scenes/Boot.unity) y [NetworkService.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Network/Services/NetworkService.cs) son:

- **Componente principal:** `PurrNet.NetworkManager` (`_dontDestroyOnLoad: 1`).
- **Transporte activo (`_transport`):** `PurrNet.Transports.PurrTransport`.
  - `_masterServer`: `https://purrtransport.purrservers.com/`
  - `_region`: `brazil`
  - `_host`: `purrtransport-brazil.purrservers.com`
  - `_useNat` (`attemptDirectConnection`): `true` (`1`) — intenta siempre conexión directa PC a PC.
  - `_natResolveTimeout`: `8` segundos — tiempo máximo intentando NAT Punchthrough antes de caer automáticamente a Relay.
  - `_timeoutInSeconds`: `5` segundos.
  - `_useWebRtcP2P`: `false` (`0`) — en escritorio (Windows/Mac/Linux) usa **UDP nativo (`LiteNetLib`)**.
- **Frecuencia de red (`_tickRate`):** `20` ticks por segundo (`50 ms` por tick).

### ¿Qué pasa con `UDPTransport` (IP/Puerto LAN)?

En `Boot.unity`, el GameObject del `NetworkManager` también tiene adjunto un componente `UDPTransport` (`127.0.0.1:5000`), pero **el campo `_transport` del `NetworkManager` apunta a `PurrTransport`**, no a `UDPTransport`.

Además, en `NetworkService.StartClient(string address, ushort port)`:
- Si `GetPurrTransport()` devuelve un `PurrTransport` (que hoy siempre existe), el parámetro `address` se interpreta como `RoomName` (código de sala).
- Por lo tanto, **hoy todas las sesiones online pasan por `PurrTransport`** (código de sala con NAT P2P / Relay). Para usar conexión directa LAN pura por IP:Puerto sin Internet, sería necesario asignar `UDPTransport` al `NetworkManager._transport` o agregar un selector de transporte en la UI.

---

## 🔌 Ciclo de Vida de una Conexión Online (Paso a Paso)

```mermaid
sequenceDiagram
    participant J1 as "PC Host (MainMenuPresenter + NetworkService)"
    participant MS as "PurrNet Master / Relay"
    participant J2 as "PC Cliente (MainMenuPresenter + NetworkService)"

    Note over J1: Al abrir el menu genera codigo ej. "TPOB-4821"
    J1->>J1: Click "Host" -> StartHostWithRoom("TPOB-4821")
    J1->>J1: NetworkManager.StartServer() + StartClient()
    J1->>MS: PurrTransportUtils.Alloc(masterServer, "brazil", "TPOB-4821")
    MS-->>J1: HostJoinInfo (secret, udpPortV2) -> Listener Connected
    J1->>J1: EnsureLobbyControllerSpawned() -> GameState.Lobby

    J2->>J2: Ingresa "TPOB-4821" -> StartClientWithRoom("TPOB-4821")
    J2->>MS: PurrTransportUtils.Join(masterServer, "TPOB-4821")
    MS-->>J2: ClientJoinInfo (host, udpPortV2, secret)
    MS-->>J1: SERVER_NAT_INTRODUCE (intenta P2P UDP directo)
    MS-->>J2: SERVER_NAT_INTRODUCE (intenta P2P UDP directo)

    alt NAT Punchthrough exitoso (< 8s)
        J2<-->J1: Conexion directa UDP (SessionLink.P2P)
    else Router/Firewall estricto (NAT simetrico)
        J2<-->MS: Trafico UDP via Relay (SessionLink.Relay)
        MS<-->J1: Reenvio transparente de paquetes
    end

    J2->>J1: RequestSyncServerRpc() en LobbyNetworkController
    J1-->>J2: BroadcastLobbyState() (LobbyStatePacket)
    Note over J1,J2: Ambos eligen rol (Legs/Torso), Ready y el Host inicia la sala
```

### Detalle clave de cada paso:
1. **Generación de código:** `MainMenuPresenter.RegenerateRoomCode()` crea un código `TPOB-XXXX` (`1000..9998`) que el Host puede copiar al portapapeles.
2. **Inicio del Host:** `NetworkService.ExecuteStartHost()` fuerza `purr.attemptDirectConnection = true`, asigna `masterServer` y llama a `_cachedManager.StartServer()` seguido de `_cachedManager.StartClient()`. En el propio Host, PurrNet conecta su cliente local a la sala y spawnea `LobbyNetworkController`.
3. **Unión del Cliente:** `NetworkService.ExecuteStartClient()` configura el mismo `roomName` y llama a `_cachedManager.StartClient()`. `PurrTransport` consulta el Master Server, autentica y negocia P2P vs. Relay.
4. **Entrada al Lobby:** Al completarse la conexión, `GameManager` cambia automáticamente de `GameState.Booting` a `GameState.Lobby`. `LobbyNetworkController` sincroniza quién ocupa `Legs`, quién ocupa `Torso`, el estado `Ready`, la sala seleccionada y permite **Swap de Roles**.
5. **Inicio de partida y Spawn:** El Host ordena la carga de escena mediante `LevelManager`. En la escena cargada, `TPOBPlayerSpawner` (solo en el servidor: `if (isServer)`) instancia los prefabs de red `LegsPlayer` y `TorsoPlayer` y asigna la propiedad (`GiveOwnership`) a cada `PlayerID` correspondiente.

---

## 🎮 Cómo se Sincroniza el Gameplay en Tiempo Real

Una vez dentro de `Room_1`–`Room_5`, el sistema opera bajo un modelo **100% Server-Authoritative**:

### 1. Envío de Inputs del Cliente al Host (`ITick` + `IPacked`)
- `LegsController` y `TorsoController` implementan `ITick` (`OnTick(float delta)` a **20 Hz**).
- En lugar de enviar floats sin comprimir o usar reflexión pesada, todos los paquetes usan serialización manual bit-a-bit (`IPacked`) con `QuantizedPacking` y secuencia circular de 8 bits (`Sequence`):
  - **Canal `Channel.Unreliable`:** inputs continuos (`SendInputServerRpc`) como dirección de movimiento y ángulo de apuntado. Incluye `IdleStopRedundancyTicks = 3` (repite 3 ticks en cero al soltar teclas para evitar que el personaje siga deslizando si se pierde un paquete UDP).
  - **Canal `Channel.ReliableOrdered`:** acciones discretas críticas (`SendReliableInputServerRpc`) como saltar, patear, agarrar/soltar, activar imán o fusionarse/separarse.

### 2. Simulación en el Host y Replicación al Cliente
- **Física:** Los `Rigidbody` de los jugadores y objetos interactuables solo simulan física real en el Host (`isServer == true`). En el Cliente se marcan como `isKinematic = true` para evitar peleas de física o desincronización.
- **Movimiento y Transformaciones:** Se replican mediante `NetworkTransform` (sin `NetworkRigidbody`). Cuando el robot está fusionado, el `NetworkTransform` del Torso se desactiva y su rotación se sincroniza vía `SyncVar<Quaternion> _syncedFusedRotation`.
- **Estado de Juego y Mecanismos:** Pausa sincronizada (`RobotCoordinator._isGamePaused`), puertas, palancas, plataformas de peso, catapulta y llaves magnéticas se validan en el servidor y se replican mediante `SyncVar<T>` y `ObserversRpc`.
- **Audio y VFX compactos:** `NetworkAudioRelay` y `LegsController` envían payloads cuantizados (`NetworkAudioPayload`, `KickEffectPayload`, `KickImpactPayload`, `QuantizedPositionPayload`) para reducir ancho de banda y evitar asignaciones de memoria (Zero-GC).

---

## 🏠 Diferencia con el Modo Local (`IsLocalMode`)

Cuando el jugador elige **Modo Local** en el menú principal (`MainMenuPresenter.StartLocalGame()`):
- Se marca `IGameManager.IsLocalMode = true`.
- **No se llama a `NetworkService.StartHost()` ni `StartClient()`**, ni se realiza ninguna conexión a Internet o a `purrservers.com`.
- `LevelManager` carga directamente la sala seleccionada y `TPOBPlayerSpawner` detecta `isOfflineOrLocal`, instanciando ambos personajes (`Legs` y `Torso`) localmente en la misma máquina.

---

## ⚠️ Implicaciones, Ventajas y Limitaciones del Modelo Actual

### Ventajas
- **Costo $0 en servidores dedicados:** No hace falta alquilar ni mantener máquinas corriendo Unity Headless en la nube.
- **Cero fricción para jugar por Internet:** El usuario no tiene que abrir puertos en su router ni conocer su IP pública; basta compartir el código `TPOB-XXXX`.
- **Baja latencia cuando el NAT lo permite:** Gracias a `_useNat = 1` (`attemptDirectConnection = true`), la mayoría de las conexiones domésticas negocian **P2P directo por UDP** y no pasan por el relay durante la partida.
- **Autoridad real contra desincronizaciones:** Al simular toda la física cooperativa (fusión, catapulta, cajas, puertas magnéticas) en un único servidor (el Host), ambos jugadores ven siempre el mismo resultado físico.

### Limitaciones a Tener en Cuenta
1. **Dependencia del Host (Sin Host Migration):** Si el Jugador 1 (Host) cierra el juego o pierde Internet, **la partida se desconecta para ambos**. PurrNet soporta migración de host (`PrepareHostMigration`), pero no está implementada en TPOB.
2. **Ventaja de ping para el Host:** El Host tiene latencia `0 ms` contra la simulación física; el Cliente experimenta el RTT de la red (P2P o a través del relay de Brasil) al enviar sus inputs y recibir el estado.
3. **Dependencia del Master Server público de PurrNet:** Al usar `https://purrtransport.purrservers.com/`, dependemos de la disponibilidad y límites del servicio gratuito de PurrNet.
   - *Camino recomendado a producción:* si el juego se publica comercialmente, se puede **auto-hostear el servidor Relay de PurrNet** (cambiando `_masterServer` a tu propio dominio) o integrar **SteamTransport** (Steam Networking Sockets) si se distribuye en Steam.
4. **Región prefijada en `Boot.unity`:** En la escena `Boot.unity`, `PurrTransport` tiene `_region: brazil` y `_host: purrtransport-brazil.purrservers.com` serializados. Como `PurrTransport.Listen()` solo consulta automáticamente el mejor servidor si `!hasRegionAndHost`, hoy el Host usa siempre el nodo de Brasil salvo que se limpie `_region`/`_host` en la escena (o en código antes de `StartServer()`).

---

## 🔗 Referencias en el Código Fuente

- [NetworkService.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Network/Services/NetworkService.cs) — Gestión de Host/Cliente, `PurrTransport` y eventos de conexión.
- [MainMenuPresenter.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/UI/MainMenuPresenter.cs) — Generación de código `TPOB-XXXX`, botones Local/Host/Join.
- [LobbyNetworkController.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Network/Services/LobbyNetworkController.cs) — Sincronización de roles, estado Ready y Swap en Lobby.
- [TPOBPlayerSpawner.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/Spawning/TPOBPlayerSpawner.cs) — Spawn en servidor, asignación de ownership y modo local.
- [QuantizedPacking.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Core/Packing/QuantizedPacking.cs) y [NetworkPayloads.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Core/Structs/NetworkPayloads.cs) — Empaquetado binario `IPacked`.
- [Boot.unity](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Scenes/Boot.unity) — Configuración serializada de `NetworkManager`, `PurrTransport` y `UDPTransport`.

---

*Documentos relacionados:* [[00_Index]] · [[02_Arquitectura]] · [[03_Diagramas]] · [[06_UI_Lobby_Pausa_Plan_de_Implementacion]] · [[09_Auditoria_Arquitectura_y_UnitTests]] · [[11_Plan_Maestro_y_Guia_Online]]
