---
title: TPOB - Animación Procedural de Piernas y Brazos mediante Curvas Bézier
tags:
  - tpob
  - procedural-animation
  - bezier-spline
  - metal-hose
  - torso-arms
  - zero-gc
created: 2026-09-29
updated: 2026-11-24
status: Implementado
---

# 🦿 Animación Procedural Analítica: Piernas (`LegsSplineHoseAnimator`) y Brazos (`TorsoProceduralArms`)

Este documento describe la arquitectura procedural implementada en producción para las extremidades de **Piernas** (`LegsPlayer`) y **Torso** (`TorsoPlayer`), basada en **Curvas de Bézier Cúbicas (Spline Hose)** resueltas en $O(1)$ con **0 B GC Alloc** y **0 bytes/s de tráfico adicional de huesos en red**.

---

## 💡 1. Ventajas Logradas Frente a Animation Rigging y `NetworkBones`

| Aspecto | Enfoque Inicial Descartado (FABRIK + `NetworkBones`) | Implementación Actual en Producción (Bézier Local Determinista) |
| :--- | :--- | :--- |
| **Cálculo Cinemático** | Iterativo aproximado con sobrecarga de `PlayableGraph`. | **Fórmula cerrada $O(1)$** en `LateUpdate` sin allocations. |
| **Forma Visual** | Estiraba los huesos como varas rígidas al caminar. | **Curvatura continua de manguera metálica** con carriles diferenciados delantero/trasero. |
| **Orientación de Pies y Manos** | Propenso a inversiones de 180° por ejes de Blender. | **Bind Pose persistente serializado** (`_hasValidBindPose`) alineado con la normal del suelo. |
| **Costo de Ancho de Banda** | Sincronizar 53+ huesos por red consumía ancho de banda continuo. | **0 B/s extra:** cada instancia calcula los huesos localmente a partir de la posición/velocidad replicada por `NetworkTransform` y el estado del controlador. |

---

## 📐 2. Modelo Matemático: La Manguera Metálica (Cubic Bézier)

Para cada extremidad flexible se evalúa en tiempo real una **Curva de Bézier Cúbica** con 4 puntos de control:

$$\mathbf{B}(t) = (1-t)^3 \mathbf{P}_0 + 3(1-t)^2 t \mathbf{P}_1 + 3(1-t) t^2 \mathbf{P}_2 + t^3 \mathbf{P}_3 \quad (t \in [0, 1])$$

Y su derivada analítica para orientar cada eslabón:

$$\mathbf{B}'(t) = 3(1-t)^2(\mathbf{P}_1 - \mathbf{P}_0) + 6(1-t)t(\mathbf{P}_2 - \mathbf{P}_1) + 3t^2(\mathbf{P}_3 - \mathbf{P}_2)$$

1. **$\mathbf{P}_0$ (Raíz):** Cadera (`Hip`) en Piernas o articulación del hombro en Torso.
2. **$\mathbf{P}_1$ (Arco Superior):** Controla la apertura lateral y altura del arco para evitar colapsos rectos.
3. **$\mathbf{P}_2$ (Control Distal):** Gobierna la caída vertical hacia el tobillo o el ángulo de aproximación de la muñeca.
4. **$\mathbf{P}_3$ (Efector Final):** Pie plantado / en zancada, o palma acoplada al suelo, objeto agarrado o cañón magnético.

---

## 🦿 3. Locomoción Cuadrúpeda en Piernas ([LegsSplineHoseAnimator.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/Player/Legs/LegsSplineHoseAnimator.cs))

1. **Paradigma `FootAnchoredCentering`:** `LegsController` soporta locomoción centrada en el polígono de apoyo de los pies plantados, dando peso mecánico real a cada zancada.
2. **Secuencia 1 a 1 con Pausa de Apoyo (`_interStepPause`):**
   * Orden cíclico `FL -> BR -> FR -> BL` manteniendo siempre un trípode estable en tierra.
   * Cenit temprano (`t = 0.30`) y caída contundente (*vertical stomp*) con micro-squash del chasis.
3. **Carriles Diferenciados Sin Cruce de Mangueras:**
   * **Patas delanteras:** mantienen curvatura interna continua (`_frontLegInwardFlex`) con continuidad C2 entre vuelo y apoyo.
   * **Patas traseras:** viajan por el carril exterior (`_flankClearanceArc`, `_steppingFlankBowWidth`) mientras la pata compañera repliega sutilmente su panza (`_companionHoseTuck`).
4. **Herramienta de Simulación Forense en Editor:**
   * Incluye *Treadmill Conveyor* (caminata infinita en el lugar en Scene View / Prefab Stage), control de cámara lenta (`_animationTimeScale`) y avance cuadro a cuadro (`+16.6 ms`) restaurando siempre el Bind Pose al salir para no ensuciar el prefab.

---

## 🦾 4. Brazos Articulados y Gateo en Torso ([TorsoProceduralArms.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/Player/Torso/TorsoProceduralArms.cs))

El sistema se extendió al Jugador 2 mediante `TorsoProceduralArms`, gobernando **ambos brazos tipo manguera (8 huesos por brazo) más 3 dedos articulados de 3 falanges por cada mano**:

1. **Modo Gateo Procedural (Separado en el Suelo):**
   * Cuando el Torso está separado y se desplaza, alterna brazadas hacia adelante anclando las palmas contra el terreno (`RaycastNonAlloc`), generando un impulso rítmico (`ComputeCrawlSupportCentroid` + *pull surge*) y balanceo corporal orgánico.
2. **Modo Manipulación y Agarre (`IsHoldingObject`):**
   * Ambas manos convergen sobre los laterales del objeto sostenido en `HoldSocket` (o la manija `Strap_Handle` de `CatapultMechanism`), cerrando las falanges de los dedos alrededor de la carga.
3. **Modo Rayo Magnético (`IsMagnetActive`) y Lanzamiento (`OnThrow`):**
   * Al activar el imán, extiende los brazos hacia adelante abriendo los dedos como emisores electromagnéticos; al lanzar, ejecuta una pose explosiva de empuje frontal temporizada (`_throwTimer`).

---

## 🔗 Referencias en el Código Fuente

- [LegsSplineHoseAnimator.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/Player/Legs/LegsSplineHoseAnimator.cs)
- [TorsoProceduralArms.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/Player/Torso/TorsoProceduralArms.cs)
- [LegsController.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/Player/Legs/LegsController.cs)
- [TorsoController.cs](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Assets/_Project/Gameplay/Player/Torso/TorsoController.cs)
- Lecciones aprendidas de Bind Pose y carriles Bézier: [Errors.md](file:///c:/Users/SaidR/Documents/GitHub/TPOB/Errors.md) (Secciones 20 y 21).
