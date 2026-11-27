---
title: Two Pilots, One Robot - Plan Maestro de Optimización Online y Guía de Invariantes
tags:
  - networking
  - purrnet
  - optimization
  - input-lag
  - architecture
  - online
  - tpob
created: 2026-11-24
updated: 2026-11-24
status: Implementado (Fases P0, P1, P2 y Telemetría P3 Activas)
---

# 🚀 Plan Maestro de Optimización Online y Guía de Desarrollo en Red (TPOB)

Este documento constituye el **estudio técnico exhaustivo y manual de ingeniería online** de **Two Pilots, One Robot (TPOB)**. Fue elaborado auditando directamente las escenas, prefabs, `ProjectSettings`, controladores de gameplay y el código interno de **PurrNet** en el repositorio.

Su propósito es doble:
1. **Servirte como hoja de ruta accionable** para llevar la conexión Host-Cliente, la estabilidad y el *input lag* al máximo nivel técnico posible.
2. **Definir las Reglas Innegociables ("Qué mantener sí o sí")** para que continúes desarrollando mecánicas, puzzles y niveles sin introducir desincronizaciones, tirones ni regresiones de red.

---

## 📊 1. Diagnóstico Forense del Online Actual

### 1.1 ¿De dónde sale el Input Lag actual del Cliente (~165 ms a ~215 ms)?

Al cruzar [TimeManager.asset](file:///c:/Users/SaidR/Documents/GitHub/TPOB/ProjectSettings/TimeManager.asset), [Boot.unity](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Scenes/Boot.unity), [LegsPlayer.prefab](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Prefabs/LegsPlayer.prefab) y [TorsoPlayer.prefab](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Prefabs/TorsoPlayer.prefab), encontramos los siguientes parámetros activos hoy:

- **Física (`Fixed Timestep`):** `0.02 s` (**50 Hz** = cada `20 ms`).
- **Red (`NetworkManager._tickRate`):** `20` (**20 Hz** = cada `50 ms`).
- **`NetworkTransform` en Jugadores y Cajas:** `_minBufferSize = 1`, `_maxBufferSize = 2`, `_interpolateSettings = 7` (`Pos | Rot | Scale`), `_ownerAuth = 0` (autoritativo en servidor).
- **`Rigidbody` en Jugadores y Cajas:** `m_Interpolate = 0` (`None`), `m_CollisionDetection = 0` (`Discrete`).

```mermaid
flowchart LR
    A["Cliente: Input en Update()"] -->|"1. Espera OnTick 20Hz (0-50ms)"| B["Envio ServerRpc"]
    B -->|"2. Red Ida (RTT/2)"| C["Host: Recibe RPC"]
    C -->|"3. Beat Jitter 50Hz/20Hz (0-20ms)"| D["Host: FixedUpdate + Tick Salida (0-50ms)"]
    D -->|"4. Red Vuelta (RTT/2)"| E["Cliente: Buffer NetworkTransform (50-100ms)"]
    E --> F["Render en Pantalla"]
```

#### Desglose matemático milisegundo a milisegundo (asumiendo 30 ms de Ping P2P o 70 ms por Relay):

| Etapa del Pipeline | Estado Actual (`20 Hz` desalineado) | Estado Objetivo (`50 Hz` 1:1 + Fast-Path) | Mejora Neta |
| :--- | :---: | :---: | :---: |
| **1. Cola local a `OnTick` (movimiento continuo)** | `0 – 50 ms` (`25 ms` prom.) | `0 – 20 ms` (`10 ms` prom.) | **`-15 ms`** |
| **1b. Cola local de acciones discretas (`Jump`/`Grab`/`Kick`)** | `0 – 50 ms` (`25 ms` prom.) | **`0 ms`** (*Fast-Path* en `Update`) | **`-25 ms`** |
| **2. Desalineación `FixedUpdate` / `OnTick` (*Beat Jitter*)** | `50 / 20 = 2.5` (`0 – 20 ms` variable) | `50 / 50 = 1.0` (**`0 ms` exacto**) | **`-10 ms` y 0 jitter** |
| **3. Espera al próximo snapshot del Servidor** | `0 – 50 ms` (`25 ms` prom.) | `0 – 20 ms` (`10 ms` prom.) | **`-15 ms`** |
| **4. Buffer de Interpolación `NetworkTransform` (`1–2` ticks)** | **`50 – 100 ms`** (`75 ms` prom.) | **`20 – 40 ms`** (`30 ms` prom.) | **`-45 ms`** |
| **Overhead interno total (sin contar el Ping de Internet)** | **~135 – 160 ms** | **~40 – 50 ms** | **🔥 `-95 a -110 ms`** |
| **Sensación total con Ping P2P de 30 ms** | **~165 – 190 ms** (pesado) | **~70 – 80 ms** (instantáneo) | **Calidad competitiva** |

---

### 1.2 El Problema Oculto del Host: Su propio cliente local sale a Internet

En [Boot.unity](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Scenes/Boot.unity#L1311), `NetworkManager._transport` apunta **únicamente** a `PurrTransport`.

Cuando la PC del Jugador 1 crea sala (`StartServer()` + `StartClient()` en [NetworkService.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Network/Services/NetworkService.cs#L226-L227)):
1. El **Servidor** abre sesión contra `purrtransport-brazil.purrservers.com` (`Alloc`).
2. El **Cliente local de esa misma PC** ejecuta `PurrTransport.StartClientInternal()` ➔ llama por HTTP a `PurrTransportUtils.Join(...)` y abre **otro socket UDP** hacia `purrtransport-brazil.purrservers.com` (intentando *Hairpin NAT* contra su propio router doméstico; si el router bloquea loopback público, **el Host se envía sus propios paquetes de protocolo a sí mismo dando la vuelta por Brasil**).
3. Además, el componente `UDPTransport` adjunto en el mismo GameObject de `Boot.unity` queda huérfano y nunca se utiliza para conexiones LAN.

---

### 1.3 Dos Bugs Críticos de Estabilidad y Calidad de Conexión

#### A. Caída total de la sesión al hacer `Alt + Tab` ([SettingsService.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Core/Settings/SettingsService.cs#L294-L297))
```csharp
private void ApplyBackgroundBehavior()
{
    Application.runInBackground = !MuteInBackground;
}
```
- **Qué provoca:** Si cualquier jugador (especialmente el Host) activa *"Silenciar en segundo plano"* en Opciones y hace `Alt + Tab` para enviar el código `TPOB-XXXX` por Discord durante más de **5 segundos** (`PurrTransport._timeoutInSeconds = 5`), Unity congela por completo el hilo principal, deja de bombear `PurrTransport` y **desconecta la partida entera por Timeout**.

#### B. Auto-selección de mejor región anulada en [Boot.unity](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Scenes/Boot.unity#L1280-L1281)
- [MainMenuPresenter.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/UI/MainMenuPresenter.cs#L306) anuncia *"Creando sala online con auto-selección de mejor ping..."*, pero en `Boot.unity` el componente `PurrTransport` tiene serializados `_region: brazil` y `_host: purrtransport-brazil.purrservers.com`.
- En [PurrTransport.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/PurrNet/Runtime/Transports/PurrTransport.cs#L1144), PurrNet solo busca el mejor servidor si `!hasRegionAndHost` (`string.IsNullOrEmpty(_region) || string.IsNullOrEmpty(_host)`). Como ambos campos están llenos, **nunca mide ping ni cambia de nodo si Brasil está saturado o caído**.

---

### 1.4 Peleas Visuales y Micro-Stutter Detectados

1. **Conflicto de rotación en `LegsController.Update()` (Cliente):**
   - En [LegsController.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/Player/Legs/LegsController.cs#L498-L503), cuando el Cliente es dueño de Piernas (`!isServer && isOwner`), aplica `transform.rotation = Quaternion.Slerp(...)` en `Update()`.
   - Pero `LegsPlayer.prefab` tiene `NetworkTransform` con `_ownerAuth = 0` y `_syncRotation = 1`, que en el mismo ciclo `Update` pisa `transform.rotation` con la orientación interpolada del servidor de hace `~100 ms`. Ambos compiten por el mismo `Transform` cada fotograma.
2. **Sin `RigidbodyInterpolation` en el Host (`m_Interpolate = 0`):**
   - En pantallas de 60, 120 o 144 Hz, la física del Host corre a `50 Hz` sin interpolar posiciones intermedias del `Rigidbody`, generando micro-tirones visuales en la cámara Cinemachine del propio Host.
3. **Colisiones `Discrete` en objetos rápidos:**
   - Jugadores lanzados por `CatapultMechanism` o cajas pateadas/arrojadas con fuerza usan `CollisionDetectionMode.Discrete`, pudiendo atravesar colliders delgados o rebotar de forma errática.

---

## 🛠️ 2. Plan de Mejora Paso a Paso (Guía de Implementación)

### FASE P0: Hosteo Ultra-Limpio y Blindaje de Conexión (Prioridad Máxima)

#### Paso P0.1 — Aislar al Host en RAM con `CompositeTransport` (`0.00 ms`)
PurrNet incluye de fábrica `CompositeTransport` ([CompositeTransport.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/PurrNet/Runtime/Transports/CompositeTransport.cs)) y `LocalTransport` ([LocalTransport.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/PurrNet/Runtime/Transports/LocalTransport.cs)). Combinarlos es la forma más limpia posible de que una PC hostee:

```mermaid
flowchart TD
    NM["NetworkManager._transport = CompositeTransport"]
    NM --> LT["[0] LocalTransport (Cola en RAM - 0.00 ms)"]
    NM --> PT["[1] PurrTransport (Codigo Sala -> P2P UDP / Relay)"]
    NM --> UT["[2] UDPTransport (LAN Directa IP:5000 - 0.2 ms)"]

    LT --- H["Cliente Local del Host (Cero Internet)"]
    PT --- C1["Amigo Online por Internet"]
    UT --- C2["Amigo en misma Red Wi-Fi / LAN"]
```

**Cómo configurarlo:**
1. En el GameObject del `NetworkManager` en `Boot.unity`, añadir `CompositeTransport` y `LocalTransport` junto a los ya existentes `PurrTransport` y `UDPTransport`.
2. Asignar en `CompositeTransport._transports`: `[LocalTransport, PurrTransport, UDPTransport]`, y asignar ese `CompositeTransport` al campo `_transport` del `NetworkManager`.
3. En `NetworkService.cs`:
   - **Al iniciar Host (`ExecuteStartHost`):**
     ```csharp
     // 1. Configurar PurrTransport para el jugador remoto
     var purr = GetPurrTransport();
     if (purr != null)
     {
         purr.roomName = !string.IsNullOrWhiteSpace(_fallbackRoomName) ? _fallbackRoomName : "TPOB-ROOM";
         purr.attemptDirectConnection = true;
         purr.masterServer = "https://purrtransport.purrservers.com/";
     }

     // 2. El cliente local del Host entra por RAM (0 ms, sin tocar Internet)
     if (_cachedManager.transport is CompositeTransport composite)
     {
         composite.ClearServerTransportFilter(); // Escucha en Local + PurrTransport + UDP LAN
         composite.SetClientTransport<LocalTransport>();
     }

     _cachedManager.StartServer();
     _cachedManager.StartClient();
     ```
   - **Al iniciar Cliente (`ExecuteStartClient`):**
     ```csharp
     if (_cachedManager.transport is CompositeTransport composite)
     {
         bool isDirectIp = IsIpOrLocalhost(_targetAddressOrCode); // ej. 127.0.0.1 o 192.168.x.x
         if (isDirectIp)
         {
             var udp = GetUDPTransport();
             udp.address = _targetAddressOrCode;
             udp.serverPort = _targetPort;
             composite.SetClientTransport<UDPTransport>();
         }
         else
         {
             var purr = GetPurrTransport();
             purr.roomName = _targetAddressOrCode;
             purr.attemptDirectConnection = true;
             purr.masterServer = "https://purrtransport.purrservers.com/";
             composite.SetClientTransport<PurrTransport>();
         }
     }
     _cachedManager.StartClient();
     ```

**Qué lográs con esto:**
- El Host abre el Lobby **instantáneamente** en `0 ms` sin depender de un `Join` HTTP hacia Brasil.
- El Host reduce a la mitad las conexiones abiertas contra el Relay de PurrNet.
- Soportás simultáneamente **Online por Código** (`TPOB-1234`) y **LAN pura sin Internet** (`192.168.1.15` / `127.0.0.1` para testear 2 builds locales con `0.1 ms` de latencia).

---

#### Paso P0.2 — Corregir `SettingsService.ApplyBackgroundBehavior()` (Fin a caídas por `Alt+Tab`)
En [SettingsService.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Core/Settings/SettingsService.cs):
- **Nunca** poner `Application.runInBackground = false`.
- Reemplazar por silencio real de audio al perder foco:
  ```csharp
  private void ApplyBackgroundBehavior()
  {
      Application.runInBackground = true;
      Application.focusChanged -= HandleApplicationFocusChanged;
      Application.focusChanged += HandleApplicationFocusChanged;
      HandleApplicationFocusChanged(Application.isFocused);
  }

  private void HandleApplicationFocusChanged(bool hasFocus)
  {
      AudioListener.pause = MuteInBackground && !hasFocus;
  }
  ```

---

#### Paso P0.3 — Habilitar Auto-Selección Real de Región por Mejor Ping
1. En `Boot.unity`, vaciar `_region: ""` y `_host: ""` en `PurrTransport` (o limpiarlos antes de `StartServer()` si el jugador dejó región en *"Automático"*).
2. De esa manera, `PurrTransport.Listen()` ejecuta `PurrTransportUtils.GetRelayServerAsync(_masterServer, token)`, midiendo RTT HTTP real contra todos los relays activos y eligiendo el más rápido disponible (ej. `brazil` si está sano y cercano, o fallback automático a `us-east` si Brasil cae).
3. En `ProjectSettings/TimeManager.asset`, reducir `Maximum Allowed Timestep` de `0.33333334` a **`0.1`** para impedir que un tirón de carga en el Host acumule 16 pasos físicos seguidos y congele los sockets UDP.

---

### FASE P1: Reducción Masiva de Input Lag (`TickRate` + *Fast-Path*)

#### Paso P1.1 — ¿Debemos subir los Ticks? Sí: Subir `_tickRate` de `20` a `50` Hz (Relación 1:1)

**Análisis de ingeniería (20 Hz vs 50 Hz vs 60 Hz):**

| Configuración | Tick Interval | Relación con Física (`FixedUpdate`) | Ancho de Banda Estimado (2P) | Veredicto |
| :--- | :---: | :---: | :---: | :--- |
| **Actual: `20 Hz` Red / `50 Hz` Física** | `50.0 ms` | `2.5 : 1` (**Asíncrono / Beat Jitter**) | `~6 – 10 KB/s` | ❌ Demasiado lento para plataformas/física precisa; introduce 95+ ms extra. |
| **Recomendada: `50 Hz` Red / `50 Hz` Física** | **`20.0 ms`** | **`1 : 1` (Sincronía Perfecta)** | **`~15 – 25 KB/s`** | ✅ **Punto dulce ideal.** Cero beat jitter, no altera alturas de salto ni fuerzas actuales. |
| **Alternativa: `60 Hz` Red / `60 Hz` Física** | `16.6 ms` | `1 : 1` (`Fixed Timestep = 0.0166667`) | `~18 – 30 KB/s` | ⚠️ Gana ~5 ms extra pero exige recalibrar sutilmente contactos/amortiguación de PhysX. |

> [!IMPORTANT]
> **Por qué `50 Hz` es seguro en TPOB:** Gracias al trabajo ya realizado con `IPacked` y `QuantizedPacking` ([QuantizedPacking.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Core/Packing/QuantizedPacking.cs)), cada `LegsInputData` o `TorsoInputData` pesa apenas **3 a 5 bytes**. A `50 ticks/s`, el cliente sube solo **~200 bytes/s – 1.5 KB/s** de inputs, y `NetworkTransform` usa `AdaptiveSyncLevel.Balanced` (no envía nada cuando los objetos están quietos). Cualquier conexión doméstica o 4G maneja 25 KB/s sin esfuerzo.

**Cambio concreto:** En `Boot.unity` (`NetworkManager._tickRate`), cambiar `20` ➔ **`50`**.

---

#### Paso P1.2 — *Fast-Path* Inmediato para Acciones Discretas (`Jump`, `Kick`, `Grab`, `Throw`, `Interact`)
Hoy en `LegsController.Update()` y `TorsoController.Update()`, cuando el cliente presiona saltar o agarrar, el flag queda guardado esperando al próximo `OnTick`. Incluso a `50 Hz` eso suma hasta `20 ms` gratis; a `20 Hz` suma hasta `50 ms`.

**Patrón recomendado:**
- **Inputs continuos (`MoveDirection`, `AimDirection`, `MagnetHeld`):** siguen enviándose **únicamente dentro de `OnTick`** por `Channel.Unreliable` (protege la red aunque el cliente juegue a 240 FPS).
- **Inputs discretos (`HasDiscreteActions == true`):** enviar `SendReliableInputServerRpc` **inmediatamente al final de `Update()`** incrementando `++_outboundInputSeq` y limpiando los flags encolados para no duplicarlos en `OnTick`:
  ```csharp
  if (isSpawned && !isServer && isOwner && inputData.HasDiscreteActions)
  {
      _idleRedundancyRemaining = hasActiveContinuous ? IdleStopRedundancyTicks : 0;
      inputData.Sequence = unchecked(++_outboundInputSeq);
      SendReliableInputServerRpc(inputData);
      // Limpiar flags discretos ya despachados; OnTick solo mandará el continuo siguiente
      _queuedJumpForTick = false;
      _queuedKickForTick = false;
      _queuedKickChargeForTick = 0f;
  }
  ```
- Gracias a que `ProcessInput` evalúa `(sbyte)(inputData.Sequence - _lastProcessedInputSeq) > 0` para los ejes continuos y procesa siempre los triggers `ReliableOrdered`, el orden causal queda 100% preservado con **0 ms de espera local**.

---

### FASE P2: Suavidad Visual a 60–144 Hz y Cero Peleas de Transform

#### Paso P2.1 — `RigidbodyInterpolation.Interpolate` en Servidor/Local y `ContinuousDynamic`
En `LegsController.OnSpawned()` / `Start()`, `TorsoController`, `GrabbableObject` y `PushableBox`:
```csharp
bool isSimulated = !isSpawned || isServer;
_rigidbody.isKinematic = !isSimulated;
_rigidbody.interpolation = isSimulated
    ? RigidbodyInterpolation.Interpolate
    : RigidbodyInterpolation.None;
_rigidbody.collisionDetectionMode = isSimulated
    ? CollisionDetectionMode.ContinuousDynamic
    : CollisionDetectionMode.ContinuousSpeculative;
```
- **Por qué tiene que ser condicional (`isSimulated`):**
  - En el **Host / Modo Local**, PhysX mueve el cuerpo a `50 Hz` y `RigidbodyInterpolation.Interpolate` suaviza el renderizado a 120/144 FPS para Cinemachine.
  - En el **Cliente**, quien interpola en cada `Update()` es `NetworkTransform`; dejar `RigidbodyInterpolation.None` evita doble interpolación.

#### Paso P2.2 — Optimizar `NetworkTransform` en Prefabs
En `LegsPlayer.prefab`, `TorsoPlayer.prefab`, `GrabbableBox.prefab` y `PushableBox.prefab`:
- `_syncScale: 0` (la escala raíz nunca cambia por lógica de red; las deformaciones *squash & stretch* de DOTween ocurren en el hijo visual).
- `_interpolateSettings: 3` (`Position | Rotation`, quitando `Scale`).
- Mantener `_minBufferSize: 1` y `_maxBufferSize: 2`: al subir `_tickRate` a `50 Hz`, este mismo buffer baja automáticamente de `50–100 ms` a **`20–40 ms`**, absorbiendo jitter de Internet sin sentirse gomoso.

#### Paso P2.3 — Eliminar Peleas de Rotación Cliente vs. Servidor
1. **En `LegsController`:** En lugar de rotar `transform.rotation` en `Update()` cuando `!isServer && isOwner` (compitiendo contra `NetworkTransform`), dejar `transform.rotation` bajo control exclusivo de `NetworkTransform` o aplicar el adelanto visual de giro sobre el sub-objeto visual (`LegsVisual`) para que el cliente vea giro instantáneo sin tirones de reconciliación.
2. **En `TorsoController` (Fusionado y Separado):**
   - En `HandleSyncedFusedRotationChanged(Quaternion newRotation)`: ignorar actualizaciones entrantes del `SyncVar` cuando `isOwner && !isServer` **mientras el jugador local esté apuntando activamente** (`_sampledAimInput.sqrMagnitude >= 0.04f`), evitando que paquetes viejos tiren hacia atrás la mira del propio dueño.
   - En estado **Separado**, permitir que `_aimPivot` rote visualmente en local para `isOwner` mientras el servidor valida la rotación física real en `FixedUpdate`.

---

### FASE P3: Diagnóstico de Red en UI y Escalado a Producción

1. **Indicador de Calidad de Enlace en Lobby / Pausa / `PerformanceMonitor` (`F3`):**
   - `PurrTransport` ya expone en tiempo real:
     - `purr.clientSessionLink` (`SessionLink.P2P` vs `SessionLink.Relay` vs `SessionLink.Resolving`).
     - `purr.clientLinkDescription` (ej. `"P2P 181.x.x.x (UDP)"` o `"Relay brazil (UDP)"`).
     - `purr.hostRelayRoundTripTime` / `purr.GetRoundTripTime(...)`.
   - Mostrar un badge discreto (`🟢 P2P Directo · 24 ms` o `🟡 Vía Relay · 62 ms`) te permite saber de un vistazo durante pruebas si el NAT Punchthrough funcionó o si están pasando por el relay.
2. **Optimización de Capas Físicas (`LayerMask`) en el Host:**
   - En `LegsPlayer.prefab` y `TorsoPlayer.prefab`, `_grabLayer`, `_magneticLayer` y `_mechanismLayer` están hoy en `~0` (`4294967295`, todas las capas). Filtrar solo las capas de interactuables/jugadores reduce las colisiones evaluadas por `OverlapSphereNonAlloc` / `OverlapCapsuleNonAlloc` en cada `FixedUpdate` del Host y evita saturar buffers `NonAlloc` en salas con mucha geometría modular.
3. **Camino a Lanzamiento Comercial (Steam / Alto Tráfico):**
   - Gracias a `CompositeTransport`, cuando publiques en Steam podés agregar **`SteamTransport`** (Steam Networking Sockets / SDR de Valve) como un transporte hijo más en `NetworkService` **sin tocar ni una línea de `LegsController`, `TorsoController` ni puzzles**, o apuntar `purr.masterServer` a una instancia propia del Relay open-source de PurrNet en un VPS económico.

---

## 🏛️ 3. Los 10 Mandamientos del Online en TPOB (Qué Mantener SÍ O SÍ)

A medida que agregues nuevas mecánicas, enemigos, trampas o salas (`Room_6` en adelante), **estas 10 invariantes arquitectónicas nunca deben romperse**:

### 1. Autoridad Física Única en el Servidor (`isKinematic = !isServer`)
- ✅ **Sí o sí:** Todo `Rigidbody` de gameplay simula fuerzas dinámicas únicamente donde `!isSpawned || isServer`. En clientes remotos es siempre `isKinematic = true`.
- ❌ **Jamás:** No agregar `NetworkRigidbody` ni aplicar `AddForce` / `linearVelocity` en clientes remotos esperando que se sincronicen solos.

### 2. Apagar `NetworkTransform` Antes de Emparentar Dinámicamente
- ✅ **Sí o sí:** Siempre que un objeto con `NetworkTransform` pase a ser hijo de otro transform en movimiento (Torso al fusionarse en `FusionSocket`, cajas/llaves en `HoldSocket`), desactivar `_networkTransform.enabled = false` **antes** de `SetParent(...)`, y volver a activarlo al desacoplar.
- ❌ **Jamás:** Dejar un `NetworkTransform` activo mientras otro script mueve su `Transform` local en `LateUpdate` o por jerarquía padre-hijo.

### 3. Serialización Binaria Explícita `IPacked` (Cero Reflexión)
- ✅ **Sí o sí:** Todo `struct` que viaje en `[ServerRpc]`, `[ObserversRpc]` o `SyncVar` debe implementar `IPacked` manualmente (usando `QuantizedPacking` para vectores/ángulos/posiciones), registrarse en `GamePackerInitializer` ([GamePackerInitializer.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Core/Packing/GamePackerInitializer.cs)) y tener test unitario round-trip en `CoreDomainUnitTests`.
- ❌ **Jamás:** Enviar structs crudos confiando en generación automática implícita sin packer registrado (provoca errores silenciosos o paquetes inflados).

### 4. Separación Estricta de Canales (`Unreliable` + `Sequence` vs `ReliableOrdered`)
- ✅ **Sí o sí:** Datos de alta frecuencia que se reemplazan cada tick (movimiento, apuntado) van por `Channel.Unreliable` con `byte Sequence` validado mediante `(sbyte)(seq - _lastSeq) > 0` y `IdleStopRedundancyTicks = 3` al detenerse. Eventos discretos irreversibles (salto, agarre, lanzamiento, activar palanca, fusión) van por `Channel.ReliableOrdered`.
- ❌ **Jamás:** Enviar ejes de movimiento por `ReliableOrdered` (causa *Head-of-Line Blocking* ante 1% de pérdida de paquetes: si un paquete se pierde, congela todos los siguientes hasta retransmitir).

### 5. Estado Persistente en `SyncVar<T>`, Efectos Efímeros en `ObserversRpc`
- ✅ **Sí o sí:** El estado real de cualquier mecanismo (`_isActivated`, `_isOpen`, `_isFused`, `_isGamePaused`, `_isGrabbed`) vive en un `SyncVar<T>` con callback `onChanged` para que funcione siempre ante cambios de estado o reconexiones. Los `[ObserversRpc]` se usan solo para disparos puntuales (sonidos `NetworkAudioPayload`, partículas, screen shake).
- ❌ **Jamás:** Depender solo de un `ObserversRpc` sin `SyncVar` para saber si una puerta está abierta o cerrada, ni usar `enabled = false` en `Awake()` sobre un `NetworkBehaviour` que dependa de `SyncVar`/ciclo de red (usar early-return booleano en `FixedUpdate`/`LateUpdate`).

### 6. Validación de Remitente en `ServerRpc` y Limpieza en `OnOwnerChanged`
- ✅ **Sí o sí:** Para conservar el **Swap de Roles** instantáneo en Lobby y Pausa, mantener `requireOwnership: false` donde corresponda pero validar siempre en la primera línea del RPC:
  ```csharp
  if (owner.HasValue && info.sender != owner.Value && !info.sender.isServer) return;
  ```
  Y sobrescribir `OnOwnerChanged` limpiando `_pendingInput`, `_hasProcessedInputSeq` y estados sostenidos (imán, carga de patada).

### 7. Cero Garbage Collection en Rutas Calientes (`AGY0011`–`AGY0016`, `UNT0028`)
- ✅ **Sí o sí:** En `Update`, `FixedUpdate`, `LateUpdate` y `OnTick`, cero `LINQ`, cero `new` de clases, cero interpolación de strings/logs, cero lambdas con captura y únicamente `Physics.*NonAlloc` con buffers lo bastante amplios (ej. `32–48` si el layer mask es ancho, o mejor aún con `LayerMask` específico). Un hipo del Garbage Collector en la PC del Host congela el servidor para los dos jugadores.

### 8. `Application.runInBackground = true` Incondicional
- ✅ **Sí o sí:** El proceso de Unity nunca debe pausar su bucle principal cuando la ventana pierde foco.

### 9. Inyección DI Segura en Clientes (`NetworkPrefabInjector`)
- ✅ **Sí o sí:** En todo `NetworkBehaviour` que se spawnee dinámicamente en partida y requiera dependencias de `VContainer`, incluir en `OnSpawned()`:
  ```csharp
  if (!isServer)
  {
      NetworkPrefabInjector.TryInjectFromActiveScope(gameObject);
  }
  ```

### 10. Paridad Absoluta Modo Local / Modo Online (`!isSpawned || isServer`)
- ✅ **Sí o sí:** Nunca preguntar solo `if (isServer)` en mecánicas de juego; usar `bool isSimulated = !isSpawned || isServer;` para que el **Modo Local** (`IsLocalMode == true`, sin red spawneada) ejecute exactamente la misma lógica autoritativa que el Host online.

---

## ✅ 4. Checklist Rápido al Crear una Nueva Mecánica o Puzzle Online

Copiá y verificá esta lista cada vez que programes un nuevo objeto interactuable o habilidad:

- [ ] ¿Funciona en **Modo Local** (`!isSpawned`) y en **Online** (`isServer`) usando `bool isSimulated = !isSpawned || isServer`?
- [ ] ¿Su `Rigidbody` configura `isKinematic = !isSimulated` e `interpolation = isSimulated ? Interpolate : None`?
- [ ] ¿Su estado duradero está en un `SyncVar<T>` y sus efectos audiovisuales en `[ObserversRpc]` con payloads `IPacked`?
- [ ] Si se creó un nuevo `struct` de red, ¿implementa `IPacked`, está registrado en `GamePackerInitializer` y tiene test en `CoreDomainUnitTests`?
- [ ] Si puede ser agarrado o emparentado, ¿desactiva `NetworkTransform` antes de emparentarse y lo restaura al soltarse?
- [ ] ¿Usa `Physics.*NonAlloc` con un `LayerMask` filtrado (no `~0`) y pasa los analizadores Roslyn (`0 errores` `AGY*` y `UNT*`)?
- [ ] ¿Se comporta correctamente si los jugadores hacen **Swap de Roles** desde el menú de Pausa a mitad de la sala?

---

## 🔗 Documentos Relacionados
- [[00_Index]] — Centro de Documentación.
- [[02_Arquitectura]] — Arquitectura general de software (`VContainer`, `UniTask`, `Cinemachine`).
- [[09_Auditoria_Arquitectura_y_UnitTests]] — Certificación de ensamblados `.asmdef`, `BitPacker` y tests unitarios.
- [[10_Sistema_Online_y_Arquitectura_de_Red]] — Explicación detallada de cómo opera hoy `PurrTransport`, NAT Punchthrough P2P y Relay.
