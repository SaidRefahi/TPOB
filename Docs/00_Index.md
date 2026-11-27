---
title: Two Pilots, One Robot - Centro de Documentación
tags:
  - hub
  - tpob
  - coop
  - architecture
  - gdd
created: 2026-09-16
updated: 2026-11-24
---

# 🤖 Two Pilots, One Robot (TPOB) — Centro de Documentación

Bienvenido a la base de conocimiento, diseño e ingeniería de **Two Pilots, One Robot (TPOB)**, un videojuego multijugador cooperativo asimétrico en **Unity 6000.3.7f1 (URP)** donde dos jugadores pilotean de forma coordinada las dos mitades físicas de un mismo robot (**Piernas** y **Torso**), tanto en **Modo Online** como en **Modo Local**.

---

## 🧭 Mapa de Contenido (MOC)

Accede a las diferentes secciones del proyecto mediante los enlaces locales de Obsidian:

| Documento | Descripción | Estado |
| :--- | :--- | :--- |
| [[01_GDD]] | **Game Design Document (GDD)**: Concepto, roles (**Piernas** y **Torso**), Fusión/Separación, nuevas mecánicas (Catapulta, Paredes/Puertas Magnéticas, Patada Cargada, Modo Local), salas actuales (`Room_1`–`Room_5` + `Victory`) y visión de 10 salas. | `Actualizado` |
| [[02_Arquitectura]] | **Informe de Arquitectura de Software**: Modelo autoritativo con **PurrNet** (`ITick`, `IPacked`, `QuantizedPacking`, `NetworkTransform`), **VContainer**, **UniTask**, **Cinemachine 3.x**, **DOTween**, **Tri-Inspector**, localización/rebinding y analizadores Roslyn. | `Actualizado` |
| [[03_Diagramas]] | **Diagramas de Sistema**: Diagramas Mermaid de clases reales, loop de gameplay, secuencia de fusión, ciclo del Lobby, DAG de ensamblados `.asmdef`, pipeline Bit-Packed y árbol Composite. | `Actualizado` |
| [[04_Plan_de_Implementacion]] | **Programa de Implementación**: Roadmap histórico de las 14 fases base más las fases de expansión completadas (Modo Local, Swap de Roles, Animación Procedural, Catapulta, `IPacked` y Unit Tests). | `Completado` |
| [[05_Plantilla_Para_Notion]] | **Plantilla para Notion**: Dashboard ejecutivo con estado real de campaña (`Room_1`–`Room_5` + `Victory`), UI, red y QA listo para Notion. | `Actualizado` |
| [[06_UI_Lobby_Pausa_Plan_de_Implementacion]] | **UI, Menú Principal, Modo Local, Lobby y Pausa**: Flujo con código `TPOB-XXXX`, Modo Local, Swap de Roles en Lobby/Pausa, pausa sincronizada, `LocalizationService` (ES/EN), Input Rebinding y escena `Victory`. | `Implementado` |
| [[07_Animacion_Procedural_Piernas_Plan_de_Implementacion]] | **Animación Procedural de Piernas y Brazos**: Marcha cuadrúpeda por curvas Bézier (`LegsSplineHoseAnimator`, `FootAnchoredCentering`) y brazos/dedos articulados con gateo procedural (`TorsoProceduralArms`). | `Implementado` |
| [[08_Patrones_de_Diseno_Gameplay]] | **Patrones de Diseño en Gameplay Jugable**: Informe técnico de los 9 patrones de diseño aplicados al runtime (Strategy, Command, Mediator, Factory, Observer RPC/Action, State, Component, Builder). | `Completado` |
| [[09_Auditoria_Arquitectura_y_UnitTests]] | **Auditoría Arquitectónica, BitPacker y Unit Tests**: Certificación del grafo `.asmdef`, cuantización `IPacked`, reglas Roslyn (`AGY0001`–`AGY0031`) y cobertura EditMode Test Runner. | `Certificado` |
| [[10_Sistema_Online_y_Arquitectura_de_Red]] | **Sistema Online y Arquitectura de Red**: Cómo funciona el modelo Listen Server (Host-Client), el rol de los servidores de PurrNet (`PurrTransport`), NAT Punchthrough P2P vs. Relay y sincronización en vivo. | `Implementado` |
| [[11_Plan_Maestro_y_Guia_Online]] | **Plan Maestro de Optimización Online y Guía de Invariantes**: Estudio forense de latencia, aislamiento con `CompositeTransport` + `LocalTransport`, alineación a `50 Hz`, *Fast-Path* de inputs y los **10 Mandamientos innegociables** para continuar el desarrollo. | `Guía Maestra` |

---

## 🛠️ Stack Tecnológico y Addons Activos

```text
Unity 6000.3.7f1 (Universal Render Pipeline - URP)
├── Red y Multiplay: PurrNet (Listen Server Autoritativo, PurrTransport P2P/Relay, NetworkTransform, ITick, IPacked Bit-Packing)
├── Inyección de Dependencias: VContainer (GameLifetimeScope, RoomLifetimeScope & NetworkPrefabInjector)
├── Tareas Asíncronas: UniTask (Zero-GC scene loading, respawn delays & transitions)
├── Control de Cámara y Visibilidad: Cinemachine 3.x (TargetGroup + Impulses), WallTransparencyCoordinator & PlayerXRaySilhouette
├── Animación Procedural y Jugo: Bezier Spline IK (LegsSplineHoseAnimator & TorsoProceduralArms) + DOTween
├── UI, Idioma y Controles: UnityEngine.InputSystem (Rebinding persistente) + LocalizationService (ES/EN)
├── Ergonomía del Editor: Tri-Inspector + Custom Level/Scene Builders
└── Calidad y Verificación: Roslyn Analyzers (AGY0001–AGY0031, UNT0002–UNT0046) + EditMode Unit Tests
```

---

## 🎯 Pilares del Proyecto

1. **Cooperación Asimétrica Real:** Ningún jugador es secundario ni mero espectador; la victoria exige sincronía continua de acciones físicas simultáneas.
2. **Física Emergente y Humor:** La descoordinación genera fallos cómicos y momentos emergentes sin que los controles se sientan toscos.
3. **Fusión & Separación Táctica:** La alternancia entre un robot pesado unificado y dos módulos especializados ágiles es la llave de cada puzzle.
4. **Cero Garbage Collection en Loops Calientes:** Cumplimiento estricto verificado por analizadores estáticos Roslyn (structs `IPacked`, pools nativos, queries `Physics.*NonAlloc`).
