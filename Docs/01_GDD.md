---
title: Two Pilots, One Robot - Game Design Document (GDD)
tags:
  - gdd
  - mechanics
  - design
  - tpob
created: 2026-09-16
updated: 2026-11-24
---

# 🎮 Game Design Document (GDD): Two Pilots, One Robot (TPOB)

## 📌 1. Visión General del Proyecto

* **Título:** Two Pilots, One Robot (TPOB)
* **Género:** Cooperativo Asimétrico de Puzzles basado en Física
* **Plataforma:** PC (Online por Código de Sala `PurrTransport` P2P/Relay · LAN · **Modo Local en la misma PC**)
* **Jugadores:** 2 Jugadores (Co-op estricto con opción de **Swap de Roles** en Lobby y Pausa)
* **Cámara y Legibilidad:** 3D con perspectiva isométrica dinámica gestionada por [[02_Arquitectura|Cinemachine 3.x]], apoyada por transparencia automática de muros (`WallTransparencyCoordinator`) y siluetas de rayos X (`PlayerXRaySilhouette`).
* **Premisa Central:** Dos jugadores controlan partes distintas de un mismo cuerpo mecánico (**Piernas** y **Torso**). Deben alternar constantemente entre operar como dos módulos separados independientes o fusionarse en un único coloso bípedo/cuadrúpedo para superar desafíos de peso, alcance, magnetismo y sincronización.

---

## 👥 2. Roles de Jugador y Capacidades

```text
                       ┌──────────────────────────────┐
                       │      ROBOT (FUSIONADO)       │
                       └──────────────┬───────────────┘
                                      │
              ┌───────────────────────┴───────────────────────┐
              ▼                                               ▼
┌───────────────────────────┐                   ┌───────────────────────────┐
│   JUGADOR 1: PIERNAS      │                   │    JUGADOR 2: TORSO       │
│  (Locomoción y Fuerza)    │                   │(Manipulación y Precisión) │
├───────────────────────────┤                   ├───────────────────────────┤
│ • Caminar / Sprint        │                   │ • Apuntado 360°           │
│ • Salto individual/fusión │                   │ • Agarre y Posicionado    │
│ • Patada simple y cargada │                   │ • Lanzamiento balístico   │
│ • Botas Magnéticas (Muros)│                   │ • Rayo Magnético Tractor  │
│ • Empujar cajas pesadas   │                   │ • Operar Catapulta Elástica│
│ • Servir de contrapeso    │                   │ • Palancas y Puertas Mag. │
└───────────────────────────┘                   └───────────────────────────┘
```

### 🦿 Jugador 1: Piernas (Locomoción, Adhesión Magnética y Demolición)
* **Función:** Es el motor físico del equipo (`LegsController`). Administra la masa (`70 kg` base, `110 kg` fusionado), la inercia, la tracción sobre paredes magnéticas y el impacto contundente.
* **Habilidades Clave Implementadas:**
  1. **Locomoción Procedural (`LegsSplineHoseAnimator`):** Movimiento omnidireccional con marcha cuadrúpeda de manguera metálica (`FootAnchoredCentering`) y modo sprint.
  2. **Salto:** Permite superar desniveles y disparar el lanzamiento cuando el robot fusionado tensa una **Catapulta Elástica** (`CatapultMechanism`).
  3. **Patada Física Simple y Cargada:** Al mantener presionado el botón de patada, carga potencia mostrando la parábola predictiva (`KickTrajectoryVisualizer`) y destello visual (`KickChargeFlash`), demoliendo muros frágiles (`BreakableWall`), lanzando cajas o impulsando al propio Torso.
  4. **Botas Magnéticas (`MagneticWall` / `MagneticBootsVisuals`):** Permiten adherirse y caminar por superficies ferromagnéticas inclinadas o verticales.
  5. **Empujar Cajas Pesadas (`PushableBox`) y Contrapeso (`WeightPlatform` / `SeeSawPlatform`):** Aporta la masa principal necesaria para vencer umbrales de peso.

### 🦾 Jugador 2: Torso y Brazos Articulados (Manipulación y Electromagnetismo)
* **Función:** Es la herramienta de interacción fina, puntería 360° y control magnético del equipo (`TorsoController` + `TorsoProceduralArms` con dedos articulados).
* **Habilidades Clave Implementadas:**
  1. **Apuntado 360° y Gateo Procedural:** Separado se desplaza arrastrándose con sus brazos mecánicos (`40 kg`); fusionado opera como torreta superior independiente sobre `FusionSocket`.
  2. **Agarrar y Colocar (`IGrabbable`):** Sujeta cajas (`GrabbableBox`) y llaves (`MagneticKey`) en su `HoldSocket` para insertarlas en receptáculos (`PuzzleSocket`).
  3. **Lanzamiento Balístico:** Proyecta objetos sostenidos siguiendo un arco parabólico configurable.
  4. **Rayo Magnético Tractor (`MagneticBeamVisualizer`):** Atrae objetos metálicos (`IMagnetic`) a distancia y permite arrastrar **Puertas Magnéticas Pesadas** (`HeavyMagneticDoor` / `IHeavyMagneticDraggable`).
  5. **Tensado de Catapulta Cooperativa (`CatapultMechanism`):** Torso sujeta la correa elástica (`Strap_Handle`), Piernas retrocede tensando las bandas y al saltar dispara un vuelo balístico calculado (`CatapultTrajectoryVisualizer`).
  6. **Accionar Mecanismos y Escalar (`LeverMechanism`, `IClimbable`):** Activa interruptores/palancas y trepa superficies habilitadas.

---

## 🔄 3. Estados del Robot: Fusión y Separación

El núcleo estratégico del juego reside en saber **cuándo permanecer unidos** y **cuándo dividirse** (gestionado por `RobotCoordinator` mediante `FusionStrategy` y `SeparationStrategy`):

| Estado | Características Mecánicas | Ventajas Tácticas | Desventajas / Riesgos |
| :--- | :--- | :--- | :--- |
| **Separados** | Dos entidades físicas independientes con `Rigidbody` autoritativo en servidor y `NetworkTransform`. Piernas corre, salta y patea; Torso gatea y manipula mecanismos cercanos. | • Cubrir dos zonas simultáneas de la sala.<br>• Pisado múltiple de `WeightPlatform`.<br>• Torso puede ser pateado o catapultado al otro lado de un foso. | • Torso es lento en el suelo y no salta.<br>• Piernas no puede agarrar llaves ni activar palancas manuales.<br>• Menor masa individual. |
| **Fusionados** | Torso se acopla al `FusionSocket` superior de Piernas (`_networkTransform` del Torso se apaga y sincroniza giro vía `_syncedFusedRotation`). Piernas mueve todo el conjunto mientras Torso apunta 360°, agarra y usa el imán. | • Masa combinada máxima.<br>• Desplazamiento rápido transportando objetos o llaves.<br>• Uso coordinado de la **Catapulta Elástica** y **Puertas Magnéticas Pesadas**. | • Un único punto de presencia espacial.<br>• No pueden activar placas distantes simultáneas sin dejar contrapesos. |

---

## 🧩 4. Mecánicas e Interacciones Cooperativas Clave

1. **Catapulta Elástica Cooperativa (`CatapultMechanism`):** En modo fusionado o separado, Torso sujeta la manija de la catapulta mientras Piernas estira la banda hacia atrás apuntando la parábola (`CatapultTrajectoryVisualizer`) y salta para salir disparados sobre abismos.
2. **Puerta Magnética Pesada (`HeavyMagneticDoor`):** Torso engancha la compuerta con el rayo magnético mientras la tracción conjunta permite desplazarla antes de que vuelva a cerrarse.
3. **Paredes Magnéticas (`MagneticWall`):** Piernas camina por muros imantados transportando a Torso fusionado hasta plataformas elevadas, o se divide para operar desde distintas cotas.
4. **Combo Lanzamiento / Patada Cargada y Dianas (`TargetButton`):** Torso lanza una caja o llave y Piernas usa la patada cargada para romper un `BreakableWall` o golpear un `TargetButton` elevado.
5. **Placas de Peso (`WeightPlatform`) y Receptáculos (`PuzzleSocket`):** Distribución estratégica de cajas (`GrabbableBox`, `PushableBox`), llaves (`MagneticKey`) y masa de los pilotos para abrir compuertas (`SlidingDoor`) evaluadas mediante árbol `Composite` (`RoomCompletion`).

---

## 🏛️ 5. Progresión de Niveles

### 5.1 Campaña Jugable Actual en Build (`Room_1` a `Room_5` + `Victory`)
Actualmente en `EditorBuildSettings.asset` se encuentran construidas e integradas **5 salas completas** encadenadas hacia `Victory.unity`:

* **`Room_1` (`Level_1` — Despertar y Catapulta):** Introducción al movimiento asimétrico, `LeverSwitch`, `TargetButton`, doble `SlidingDoor` y cruce de abismo mediante `CatapultMechanism`.
* **`Room_2` (`Level_2` — Fuerza Magnética y Demolición):** Coordinación de tracción con `HeavyMagneticDoor`, demolición de `BreakableWall` con patada y posicionamiento de `PushableBox` (×2).
* **`Room_3` (`Level_3` — Sincronía de Pesos):** Resolución multi-placa combinando `WeightPlatform` (×3), `GrabbableBox` (×3), `BreakableWall` y `SlidingDoor` (×3).
* **`Room_4` (`Level_4` — Paredes Imantadas y Llave Magnética):** Navegación vertical con `MagneticWall` (×2), recuperación e inserción de `MagneticKey` en `PuzzleSocket`, `WeightPlatform` y `BreakableWall`.
* **`Room_5` (`Level_5` — Prueba Maestra Multi-Muro):** Desafío avanzado con `MagneticWall` (×8), doble circuito de `MagneticKey` (×2) + `PuzzleSocket` (×2), `WeightPlatform`, `GrabbableBox`, `BreakableWall` y triple `SlidingDoor`.
* **`Victory` (`Victory.unity`):** Cierre celebratorio de campaña con retorno limpio al menú principal.

### 5.2 Visión Expandida Original (Arco Conceptual de 10 Salas)
Para futuras iteraciones de contenido (`Room_6` a `Room_10`), se conserva en diseño:
* **Sala 6 — Doble Conmutador Temporizado:** Uso intensivo de `TimedMechanismCondition` en extremos opuestos.
* **Sala 7 — La Torre Vertical:** Escalada asimétrica y relevo vertical de cargas.
* **Sala 8 — El Calzo Móvil:** Transporte cuesta arriba combinando patada cargada y retención magnética.
* **Sala 9 — Circuito de Balancines:** Equilibrio dinámico sobre `SeeSawPlatform` (componente ya implementado en `Game.Gameplay`).
* **Sala 10 — El Reactor:** Secuencia final multi-fase combinando todas las mecánicas a contrarreloj.

---

## 🎪 6. Filosofía de Diseño y Humor Físico

* **"Fallar es Divertido":** Si Piernas patea mientras Torso intenta encajar una llave con precisión, el objeto o compañero sale despedido cómicamente (`TumbleController` + `ImpactFeedbackSystem`).
* **Tolerancia Cero a la Frustración:** Caer en un `KillVolume` reaparece al jugador en el último `Checkpoint` activo en ~1.5 segundos (`RespawnCoordinator` con `UniTask`) sin reiniciar los puzzles ya resueltos de la sala.
* **Accesibilidad Cooperativa:** Soporte para jugar tanto a distancia (**Online**) como compartiendo equipo (**Modo Local**), con cambio de idioma instantáneo (`ES`/`EN`) y reasignación completa de controles.
