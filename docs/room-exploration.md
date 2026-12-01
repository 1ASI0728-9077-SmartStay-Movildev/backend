# SmartStay · Arquitectura de exploración de habitaciones

## Componentes

```mermaid
flowchart LR
    Admin["Administrador · Vue"] --> Gateway["API Gateway"]
    Guest["Huésped · Vue y Three.js"] --> Gateway
    Gateway --> REST["Accommodations · RoomsController"]
    REST --> IAM["IAM · identidad y alcance hotelero"]
    REST --> Validator["Aplicación · validación de layout y exploración"]
    REST --> Assembler["Ensambladores REST · escena y manifiesto"]
    REST --> Room["RoomCommandService · agregado Room"]
    Room --> EF["Repositorio y unidad de trabajo · EF Core"]
    EF --> DB["MySQL · rooms"]
    Gateway --> Media["Recursos estáticos /tours"]
    Assembler --> Guest
```

## Secuencia

```mermaid
sequenceDiagram
    actor A as Administrador
    actor H as Huésped
    participant V as Vue
    participant API as Accommodations
    participant DB as MySQL
    A->>V: Selecciona una habitación del inventario
    V->>API: GET /rooms/{id}/exploration con JWT
    API->>DB: Lee Room, layout, exploración y revisión
    API-->>V: Configuración y contratos de vista previa
    A->>V: Edita layout, escenas y conexiones
    V->>API: POST /rooms/{id}/exploration/preview
    API-->>V: 200 con contratos o 400 con errores
    V->>API: PUT /rooms/{id}/exploration con revisión
    API->>DB: Actualiza layout y configuración en una escritura condicional
    DB-->>API: Fila guardada o conflicto de concurrencia
    API-->>V: 200 con revisión nueva o 409
    H->>V: Abre 3D o recorrido 360°
    V->>API: GET /rooms/{id}/vr o /tour
    API->>DB: Lee la configuración guardada
    API-->>V: Escena o manifiesto
    V->>V: Carga medios y renderiza con Three.js
```

Todas las rutas de API del diagrama incluyen el prefijo `/api/v1`.

## Modelo de datos y compatibilidad

- `rooms.layout` conserva el JSON de dimensiones, piso, paredes, puerta, ventanas y camas.
- `rooms.exploration` es un JSON nullable del agregado existente. Puede guardar un punto de entrada, un modelo GLB con posición y escala, una escena inicial y los nodos. Cada nodo tiene ID, nombre, recurso de imagen o posición de cámara y hotspots dirigidos a otros nodos.
- `rooms.exploration_revision` comienza en cero. EF Core la usa como token de concurrencia y el comando la incrementa en cada guardado. La configuración y el layout se guardan juntos.
- `rooms.tour_path` retiene el valor legado. La lectura prefiere un recorrido configurado. Con medios de imagen faltantes intenta un recorrido ilustrativo si hay layout válido. Sin escenas explícitas conserva el recorrido legado cuando sus recursos están disponibles.
- La migración `20261201000000_AddRoomExploration` agrega dos columnas sin reemplazar los layouts, rutas ni IDs. Debe ejecutarse en el ambiente de destino antes de iniciar la versión nueva de Accommodations. El workflow de GitHub construye y publica imágenes. La migración se aplicó y comprobó en MySQL local.

## API REST

| Método y ruta | Acceso | Resultado |
|---|---|---|
| `GET /api/v1/rooms/{id}/exploration` | Admin del hotel o `chain_admin` según las reglas vigentes | Layout, configuración, revisión, escena y recorrido efectivos |
| `POST /api/v1/rooms/{id}/exploration/preview` | Mismo alcance | Valida y arma los contratos sin guardar |
| `PUT /api/v1/rooms/{id}/exploration` | Mismo alcance | Guarda layout y configuración con control de revisión |
| `PUT /api/v1/rooms/{id}/layout` | Mismo alcance | Conserva la configuración y verifica que sea compatible con el layout nuevo |
| `GET /api/v1/rooms/{id}/vr` | Público | Escena métrica, punto inicial y, si se configuró, asociación del modelo GLB |
| `GET /api/v1/rooms/{id}/tour` | Público | Manifiesto con escenas y hotspots |
| `GET /tours/room-{id}/manifest.json` | Público | Alias compatible para el manifiesto |

El diseñador recibe `401` sin sesión, `403` para un rol sin permiso o un hotel ajeno, `404` si falta la habitación, `400` con los errores de validación y `409` cuando la revisión cambió. Swagger publica las operaciones de configuración y sus contratos. Las imágenes y GLB configurados deben existir bajo `/tours`. El diseñador asocia recursos que ya están servidos desde esa ruta.

Ejemplo de cuerpo para `preview` o `PUT` con una escena ilustrativa. El valor de `revision` debe venir de la lectura de la habitación.

```json
{
  "revision": 0,
  "layout": {
    "widthM": 4, "lengthM": 5, "heightM": 2.7,
    "floor": "Wood", "wallColor": "#EFE9DF",
    "door": {"wall": "S", "offset": 0.4, "width": 0.9},
    "windows": [{"wall": "N", "offset": 1, "width": 2}],
    "beds": [{"type": "TwoPlazas", "x": 2, "z": 1.3, "rotationDeg": 0}]
  },
  "configuration": {
    "spawn": {"x": -1, "y": 1.6, "z": 1.5, "yawDeg": 15},
    "model": null,
    "startNodeId": "entry",
    "nodes": [
      {
        "id": "entry", "name": "Entrada", "panorama": null,
        "viewpoint": {"x": -1, "y": 1.6, "z": 1.5, "yawDeg": 15},
        "links": [{"nodeId": "west", "yaw": 0.3, "pitch": 0}]
      },
      {
        "id": "west", "name": "Lateral", "panorama": null,
        "viewpoint": {"x": -1.4, "y": 1.6, "z": -1, "yawDeg": -90},
        "links": [{"nodeId": "entry", "yaw": 2.8, "pitch": 0}]
      }
    ]
  }
}
```

Un editor fotográfico usa un archivo panorámico en cada campo `panorama`. Un modelo puede asociarse con `{"path":"/tours/hotel/model.glb","placement":{"x":0,"y":0,"z":0,"yawDeg":0},"scale":1}` si el recurso está disponible.

## Fundamentos para la sustentación

- **Coordenadas.** Las camas del plano se miden desde una esquina. El ensamblador las convierte al origen centrado con `x' = x − ancho/2` y `z' = z − largo/2`. Las escenas, la cámara inicial y la colocación del GLB usan metros desde ese centro.
- **Colisión.** Para comprobar un punto frente a una cama rotada, se lleva el vector relativo a los ejes de la cama mediante la rotación inversa. Se comparan sus componentes con las semidimensiones más el margen. También se validan la altura, el perímetro, dimensiones de aberturas y cruces entre ventanas o puertas.
- **Hotspots.** El recorrido es un grafo dirigido. Dos recorridos de alcance, sobre el grafo original y sobre su inverso, comprueban que todas las escenas tengan ruta de ida y vuelta desde la inicial. Se rechazan enlaces duplicados, enlaces a la misma escena y destinos inexistentes.
- **Renderizado.** Three.js proyecta los ángulos del hotspot desde la cámara a pantalla. El panorama de imagen se texturiza en una esfera y el ilustrativo se dibuja desde una cámara interior. El cliente verifica la caja del GLB y muestra la geometría base si no se puede cargar. WebXR utiliza la escena del mismo contrato.
- **Patrones y calidad.** El agregado `Room` concentra los datos; el comando y la unidad de trabajo escriben; el repositorio abstrae EF; los ensambladores traducen al contrato REST. La separación favorece mantenibilidad y reutilización. Los permisos y la enumeración de medios del mismo origen protegen el acceso. La revisión evita sobreescrituras silenciosas y los contratos legados favorecen compatibilidad.

## Reproducción

Con una base y usuarios semilla locales, aplicar la migración con el migrador existente. Abrir `/accommodations` como administrador, elegir la habitación 102 y abrir **Diseñador de habitación**. Copiar el recorrido actual al borrador, cambiar la escena inicial, validar, recorrer la vista previa y guardar. Luego abrir `/explore/102` como huésped para verificar el manifiesto público.

La prueba `RoomExplorationIntegrationTests` se ejecuta contra un gateway local. Verifica autorización, alcance por hotel, previsualización sin persistencia, guardado, lectura pública y rechazo de revisiones antiguas. Restaura la configuración de la habitación de prueba al terminar.
