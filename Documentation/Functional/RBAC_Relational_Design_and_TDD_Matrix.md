# Diseño relacional RBAC y matriz TDD

**Repositorio:** `KUKULCAN.SharedKernel.Auth`  
**Rama de trabajo:** `FEATURES/Business-Roles-Permissions-RBAC-JWT-Claims`  
**Fecha:** 2026-12-05  
**Estado:** Especificación técnica consolidada; implementación RBAC inicial y validación de los tres proveedores en curso.  
**Alcance:** implementación y pruebas autorizadas siguiendo TDD; commit, push, PR y merge requieren autorización independiente.

## 1. Autoridad y criterios de diseño

Este documento desarrolla las decisiones funcionales aprobadas en el documento `Diseno_Funcional_KUKULCAN_SharedKernel_Auth.docx` y las decisiones posteriores confirmadas durante el diseño RBAC.

La implementación debe extender las entidades y el `AuthDbContext` existentes. No debe crear un segundo modelo de usuarios, tenants, pertenencias, reloj ni infraestructura de persistencia. Se mantienen `AuthUserEntity`, `AuthTenantMembershipEntity`, `AuthFederatedIdentityEntity`, `AuthDbContext`, `ITenantContext` e `IClock`.

Las entidades nuevas y los contratos públicos utilizarán GUID. La tabla de relación rol-permiso es interna y puede utilizar una clave primaria compuesta sin GUID propio.

## 2. Decisiones funcionales consolidadas

### 2.1 Catálogos y alcance

1. Los módulos, permisos y roles forman catálogos comunes, no duplicados por tenant.
2. Cada rol pertenece a un único módulo.
3. Cada permiso pertenece a un único módulo.
4. Una asignación vincula un usuario, un tenant y un rol.
5. El usuario debe tener una pertenencia existente al tenant de la asignación.
6. Un usuario puede tener varios roles en un mismo módulo y tenant.
7. La autorización combina mediante unión los permisos de todos los roles activos para ese usuario, tenant y módulo.
8. No se combinan roles de otros módulos ni asignaciones de otros tenants.
9. No se han aprobado permisos directos, herencia de roles ni una política de denegación explícita.

### 2.2 Códigos de módulos, permisos y roles

Se aplicará una única política centralizada en Auth:

- La entrada admite letras ASCII mayúsculas o minúsculas, punto (`.`) y guion bajo (`_`).
- Auth convierte las letras ASCII minúsculas a mayúsculas antes de persistir o comparar.
- Longitud máxima: **128 caracteres**.
- La gramática canónica es `^[A-Z]+(?:_[A-Z]+)*(?:\.[A-Z]+(?:_[A-Z]+)*)*$`.
- Cada segmento comienza y termina con una letra; el punto separa segmentos y el guion bajo separa palabras dentro de un segmento.
- No se permiten acentos, caracteres no ASCII, espacios, guiones, dígitos ni otros símbolos.
- No se transliteran ni sustituyen caracteres inválidos. Por ejemplo, `GESTIÓN` se rechaza; no se transforma en `GESTION`.
- No se recortan espacios silenciosamente: cualquier espacio hace inválido el código.
- Los códigos nulos o vacíos son inválidos.
- Las búsquedas reciben la misma normalización que las escrituras.

Algoritmo: comprobar longitud, validar los caracteres ASCII admitidos, convertir con `ToUpperInvariant()` y validar la gramática canónica. La validación previa ASCII evita transformaciones Unicode inesperadas.

La base de datos protege también la forma canónica mediante CHECK constraints equivalentes por proveedor. La comparación de códigos se apoya en el hecho de que solo se almacenan letras ASCII mayúsculas y no depende de aceptar casing alternativo en SQL directo.

### 2.3 Asignación, revocación y expiración

- La asignación tiene un GUID propio y no se reutiliza.
- La revocación es lógica; los registros históricos se conservan permanentemente.
- Una asignación revocada no se reactiva ni se elimina físicamente.
- Reasignar el mismo rol al mismo usuario y tenant requiere revocar primero la asignación anterior e insertar una fila nueva con GUID diferente.
- La unicidad se aplica a `(UserId, TenantId, RoleId)` mientras `RevokedAtUtc IS NULL`.
- Una asignación expirada pero no revocada sigue ocupando esa unicidad. La expiración no libera la clave.
- `ExpiresAtUtc` es opcional. Se evalúa en cada autorización con UTC y no requiere proceso de fondo ni actualización de estado.
- En el instante exacto `UtcNow >= ExpiresAtUtc`, la asignación deja de conceder permisos.
- Revocación y expiración son independientes.

### 2.4 JWT y autorización efectiva

- El host valida criptográficamente el JWT y obtiene el `UserId` y el `TenantId` autenticados.
- En cada operación protegida, el host solicita a Auth la autorización actual para usuario, tenant, módulo y permiso.
- Los claims de rol/permisos de un JWT no son autoridad de autorización y nunca conceden acceso por sí solos.
- Auth consulta el estado persistido autoritativo en cada evaluación. No se permite caché positiva de autorización.
- La revocación o expiración afecta a la siguiente evaluación, incluso con JWT emitidos previamente.
- Si Auth o la persistencia no están disponibles, el host deniega el acceso (fail closed).
- Auth no valida ni firma el JWT. La firma, issuer, audience y lifetime siguen siendo responsabilidad del host.
- El contrato de autorización recibe explícitamente `UserId` y `TenantId`. El tenant recibido debe coincidir con el contexto autenticado/scoped de `ITenantContext`; el parámetro no puede eludir el aislamiento.

## 3. Modelo relacional propuesto

### 3.1 Entidades nuevas

| Entidad | Identificador | Propósito |
|---|---|---|
| `AuthModuleEntity` | `ModuleId : Guid` | Catálogo común de módulos. |
| `AuthPermissionEntity` | `PermissionId : Guid` | Permiso atómico perteneciente a un módulo. |
| `AuthBusinessRoleEntity` | `RoleId : Guid` | Rol de negocio común perteneciente a un módulo. |
| `AuthBusinessRolePermissionEntity` | `(RoleId, PermissionId)` | Relación interna entre rol y permiso. |
| `AuthRoleAssignmentEntity` | `AssignmentId : Guid` | Concesión histórica de un rol a un usuario en un tenant. |
| `AuthActorEntity` | `ActorId : Guid` | Identidad auditable que realiza una asignación o revocación. |

No se propone duplicar `AuthUserEntity` ni `AuthTenantMembershipEntity`.

### 3.2 Columnas y restricciones principales

**AuthModuleEntity**

- `ModuleId` GUID, PK.
- `Code` obligatorio, canónico y único globalmente.
- `Name` y `Description` descriptivos.
- `IsActive` obligatorio, por defecto `true`. Un módulo inactivo no puede autorizar permisos.

**AuthPermissionEntity**

- `PermissionId` GUID, PK.
- `ModuleId` GUID, FK a módulo.
- `Code` obligatorio, canónico.
- Restricción única `(ModuleId, Code)`.
- `IsActive` obligatorio, por defecto `true`. Un permiso inactivo no concede autorización.
- Clave alternativa única `(PermissionId, ModuleId)`, necesaria para la FK compuesta desde la relación rol-permiso.

**AuthBusinessRoleEntity**

- `RoleId` GUID, PK.
- `ModuleId` GUID, FK a módulo.
- `Code` obligatorio, canónico.
- Restricción única `(ModuleId, Code)`.
- `IsActive` obligatorio, por defecto `true`. Un rol inactivo no concede permisos ni puede recibir nuevas asignaciones.
- Clave alternativa única `(RoleId, ModuleId)`, necesaria para la FK compuesta desde la relación rol-permiso.
- La reactivación restaura disponibilidad, pero no altera ni reactiva asignaciones revocadas; las asignaciones no revocadas y no expiradas vuelven a ser evaluables.

**AuthBusinessRolePermissionEntity**

- `RoleId` GUID, FK compuesta con `ModuleId` hacia el rol.
- `PermissionId` GUID, FK compuesta con `ModuleId` hacia el permiso.
- `ModuleId` GUID, común a ambos extremos.
- PK `(RoleId, PermissionId)`.
- Las dos FK compuestas garantizan en la propia base de datos que un rol solo se relacione con permisos de su mismo módulo.

**AuthRoleAssignmentEntity**

- `AssignmentId` GUID, PK.
- `UserId` GUID y `TenantId` GUID.
- `RoleId` GUID, FK a rol.
- FK compuesta `(UserId, TenantId)` hacia la PK existente de `AuthTenantMembershipEntity`.
- `AssignedByActorId` GUID, FK obligatoria a actor.
- `AssignedAtUtc` obligatorio.
- `AssignmentReason` nullable.
- `ExpiresAtUtc` nullable.
- `RevokedByActorId` GUID nullable, FK a actor.
- `RevokedAtUtc` nullable.
- `RevocationReason` nullable.
- CHECK: `RevokedAtUtc` y `RevokedByActorId` deben ser ambos NULL o ambos NOT NULL.
- Índice único condicionado a `RevokedAtUtc IS NULL` sobre `(UserId, TenantId, RoleId)`. La condición no incluye `ExpiresAtUtc`.

Las relaciones históricas con usuarios, roles y actores deben impedir la eliminación física de registros referenciados. La API de Auth no ofrecerá una operación de borrado de asignaciones. La protección frente a borrado SQL directo debe validarse y concretarse por proveedor antes de afirmar que el historial es inmutable ante cualquier acceso a la base de datos.

### 3.3 AuthActorEntity: identidad de auditoría

Se adopta un registro de actores con tres tipos:

- `HUMAN`: actor asociado uno a uno a un `AuthUserEntity`.
- `SERVICE`: aplicación o proceso automatizado con identidad propia.
- `SYSTEM`: identidad interna reservada para operaciones internas de Auth sin actor externo.

Columnas propuestas:

- `ActorId` GUID, PK.
- `ActorType` obligatorio: `HUMAN`, `SERVICE` o `SYSTEM`.
- `UserId` GUID nullable; obligatorio para `HUMAN`, nulo para `SERVICE` y `SYSTEM`.
- Para un actor `HUMAN`, `ActorId` tendrá el mismo valor GUID que `UserId`. Esto permite una identidad humana determinista y evita generar identificadores artificiales durante el backfill.
- `Code` obligatorio y único para identificar al actor. Para humanos Auth genera `HUMAN_<UserId en formato N>`; para servicios se provisiona un código estable; el actor interno utiliza el código reservado `AUTH.SYSTEM`. El formato de `Code` de actor es independiente de la normalización de códigos de módulos, permisos y roles.
- `Name` descriptivo; puede ser nullable si la identidad se resuelve por `UserId`/`Code`.
- `IsActive` obligatorio.

Restricciones:

1. CHECK que vincule `ActorType` y nulabilidad de `UserId`.
2. FK `UserId` a `AuthUserEntity.UserId`, con borrado restringido.
3. Unicidad de `UserId` no nulo para garantizar como máximo un actor humano por usuario.
4. Unicidad de `Code`.
5. `AUTH.SYSTEM` queda reservado al único actor de tipo `SYSTEM`; no se podrá asignar ese código a actores humanos o de servicio.
6. Los actores referenciados por asignaciones históricas no se eliminan.
7. Un actor inactivo no puede iniciar nuevas asignaciones ni revocaciones; su presencia en el historial no se altera.

**Resolución confiable del actor:**

- Para una persona, Auth deriva el actor de la identidad autenticada y su `UserId`; no acepta un `ActorId` arbitrario enviado por el cliente.
- Para un servicio, el host autentica primero la identidad de servicio y la mapea a un actor `SERVICE` previamente provisionado. El identificador del actor se obtiene de ese contexto confiable, no de un campo libre de la petición.
- `SYSTEM` solo puede ser seleccionado por código interno confiable de Auth; nunca por una petición externa.
- La biblioteca Auth no sustituye al mecanismo de autenticación de servicios del host.
- El permiso funcional para administrar roles y asignaciones debe verificarse por el host/Auth; la mera existencia de un actor no le concede capacidad administrativa.

La migración inicial del modelo RBAC creará un actor `HUMAN` para cada `AuthUserEntity` existente, usando `ActorId = UserId` y el código determinista `HUMAN_<UserId en formato N>`. Los usuarios creados después de la migración obtendrán su actor en la misma operación transaccional de persistencia de Auth. El actor `AUTH.SYSTEM` se provisionará mediante migración/seed con un GUID fijo idéntico en los tres proveedores. `UserId` tendrá un índice único condicionado a valores no nulos: índice parcial en PostgreSQL, índice filtrado en SQL Server e índice UNIQUE nullable en MySQL (que permite múltiples NULL).

### 3.4 Relaciones

```text
AuthModule 1 ─── N AuthPermission
AuthModule 1 ─── N AuthBusinessRole
AuthBusinessRole N ─── N AuthPermission
  (AuthBusinessRolePermission; ambas FK compuestas incluyen ModuleId)

AuthUser 1 ─── N AuthRoleAssignment
AuthTenantMembership 1 ─── N AuthRoleAssignment
AuthBusinessRole 1 ─── N AuthRoleAssignment

AuthUser 1 ─── 0..1 AuthActor (HUMAN)
AuthActor 1 ─── N AuthRoleAssignment (AssignedByActor)
AuthActor 1 ─── 0..N AuthRoleAssignment (RevokedByActor)
```

La relación de asignación con pertenencia usa exactamente `(UserId, TenantId)`; no basta con una FK aislada a usuario porque no demostraría la pertenencia al tenant concedido.

## 4. Contrato de autorización propuesto

Contrato público candidato:

```csharp
public interface IAuthAuthorizationService
{
    Task<bool> IsAuthorizedAsync(
        Guid userId,
        Guid tenantId,
        string moduleCode,
        string permissionCode,
        CancellationToken cancellationToken = default);
}
```

Comportamiento:

- Normaliza y valida los códigos con el normalizador central de Auth.
- Comprueba que `tenantId` coincide con el tenant autenticado del contexto scoped.
- Captura `IClock.UtcNow` una sola vez por evaluación.
- Considera asignaciones del usuario y tenant solicitados, no revocadas y no expiradas.
- Obtiene roles del módulo solicitado y realiza la unión de sus permisos.
- Devuelve `false` ante usuario, tenant, módulo o permiso desconocido, ausencia de asignaciones o ausencia del permiso solicitado.
- La cancelación se propaga.
- Los errores de persistencia no se convierten en autorización positiva ni se silencian. Se propagan al host, que debe denegar la petición.
- No mantiene caché positiva.

Los detalles de excepción para GUID vacíos/códigos inválidos y la representación de errores de infraestructura deben fijarse al redactar el contrato técnico final; no se deben ocultar errores de infraestructura devolviendo un falso resultado que parezca una denegación ordinaria.

## 5. Estrategia de persistencia por proveedor

### 5.1 Elementos comunes

- Todas las entidades nuevas pertenecen al modelo de `AuthDbContext`.
- Las migraciones existentes no se editan; se agregan migraciones incrementales para cada proveedor.
- Se preservan usuarios, pertenencias e identidades federadas existentes.
- PostgreSQL y SQL Server mantienen el esquema `Auth`.
- MySQL no dispone de un esquema `Auth` separado: las tablas se crean en la base de datos configurada para Auth.
- Los GUID respetan las convenciones ya existentes: PostgreSQL `uuid`, SQL Server `uniqueidentifier`, MySQL `char(36)`.
- Las pruebas de migración deben validar el modelo y SQL realmente generado por las versiones de proveedor instaladas.

### 5.2 Unicidad de asignación no revocada

**PostgreSQL**

Índice único parcial:

```sql
CREATE UNIQUE INDEX ...
ON Auth.AuthRoleAssignments (UserId, TenantId, RoleId)
WHERE RevokedAtUtc IS NULL;
```

**SQL Server**

Índice único filtrado:

```sql
CREATE UNIQUE INDEX ...
ON Auth.AuthRoleAssignments (UserId, TenantId, RoleId)
WHERE RevokedAtUtc IS NULL;
```

**MySQL 8.4**

MySQL no ofrece el mismo índice parcial/filtrado. Estrategia propuesta: columna generada nullable, por ejemplo `NonRevokedMarker`, con expresión equivalente a:

```sql
CASE WHEN RevokedAtUtc IS NULL THEN 1 ELSE NULL END
```

Se crea un índice único sobre `(UserId, TenantId, RoleId, NonRevokedMarker)`. En las filas no revocadas el marcador es 1 y la tupla queda protegida; en filas revocadas el marcador es NULL y MySQL permite conservar múltiples registros históricos con la misma tupla. La expiración no interviene en la expresión.

La columna generada `NonRevokedMarker` y el índice único compuesto se han generado y ejecutado en MySQL 8.4 mediante `MySql.EntityFrameworkCore`. La suite de integración valida que una asignación expirada pero no revocada sigue bloqueando duplicados y que la revocación permite una nueva fila. El contenedor de integración habilita `--log-bin-trust-function-creators=1` para permitir la creación de triggers con binary logging; en instalaciones con binary logging activo debe configurarse el servidor de forma equivalente y el usuario de migraciones necesita privilegio `TRIGGER`.

### 5.3 Restricciones de códigos por proveedor

Las restricciones CHECK verifican la gramática canónica completa y rechazan cadenas vacías, casing no canónico, acentos, caracteres no ASCII y separadores mal colocados:

- PostgreSQL: expresión regular con colación `C` y patrón `^[A-Z]+(_[A-Z]+)*([.][A-Z]+(_[A-Z]+)*)*$`.
- SQL Server: `Latin1_General_100_BIN2`, validación de caracteres permitidos, letras en los extremos y rechazo de separadores consecutivos o adyacentes.
- MySQL 8.4: `REGEXP_LIKE(Code, '^[A-Z]+(_[A-Z]+)*([.][A-Z]+(_[A-Z]+)*)*$', 'c')`.

Los índices únicos de códigos son equivalentes funcionalmente porque las restricciones solo permiten almacenar el formato canónico en mayúsculas. La normalización de Auth no sustituye estas defensas de persistencia.

### 5.4 Fechas UTC

La aplicación siempre proporciona y evalúa instantes UTC. Mapeo candidato que debe validarse:

- PostgreSQL: `timestamp with time zone` (`timestamptz`).
- SQL Server: `datetimeoffset(7)`, normalizado a offset UTC.
- MySQL: `datetime(6)` con convención explícita de almacenar y leer UTC; no confiar en conversiones implícitas de zona horaria de sesión.

Las propiedades de asignación MySQL se mapean a `datetime(6)`. Las pruebas de integración ejercitan fechas UTC y la evaluación `ExpiresAtUtc > UtcNow`; queda pendiente ampliar casos de precisión exacta y round-trip de límites para los tres motores.

## 6. Matriz TDD

La matriz define el comportamiento esperado; no significa que los tests estén implementados ni ejecutados. Los tests de integración comunes se ejecutarán con el mismo contrato sobre los tres proveedores.

### 6.1 Normalización de códigos (unitarias)

| ID | Escenario | Resultado esperado |
|---|---|---|
| COD-001 | Código ASCII en minúsculas | Normalizado a mayúsculas. |
| COD-002 | Código ya en mayúsculas | Se conserva sin cambios. |
| COD-003 | Letras y puntos/guiones bajos | Se acepta y normaliza. |
| COD-004 | Vocal acentuada o letra con diacrítico | Rechazo; nunca transliteración. |
| COD-005 | Carácter Unicode no ASCII | Rechazo. |
| COD-006 | Espacio, tabulador o salto de línea | Rechazo; no se recorta silenciosamente. |
| COD-007 | Guion, dígito u otro símbolo | Rechazo. |
| COD-008 | Nulo o cadena vacía | Rechazo. |
| COD-009 | Mismo código escrito en distinto casing | Produce el mismo código canónico. |
| COD-010 | Búsqueda con casing diferente | Resuelve el mismo registro tras normalización. |

### 6.2 Actores y auditoría (unitarias)

| ID | Escenario | Resultado esperado |
|---|---|---|
| ACT-001 | Usuario humano existente | Se resuelve su actor HUMAN único. |
| ACT-002 | Alta de usuario humano nuevo | Auth crea su actor HUMAN en la misma operación transaccional; no puede quedar usuario persistido sin actor. |
| ACT-003 | Servicio autenticado y provisionado | Se resuelve su actor SERVICE específico. |
| ACT-004 | Identidad de servicio no autenticada/no mapeada | Se rechaza; no se acepta ActorId libre del cliente. |
| ACT-005 | Operación interna autorizada de Auth | Usa el actor SYSTEM reservado. |
| ACT-006 | Petición externa intenta seleccionar SYSTEM | Se rechaza. |
| ACT-007 | Actor inexistente | Asignación/revocación rechazada por integridad. |
| ACT-008 | Actor inactivo | No puede iniciar nuevas operaciones auditables. |
| ACT-009 | Actor HUMAN asociado a otro usuario | No puede atribuirse la operación a ese usuario. |
| ACT-010 | Actor desactivado después de una asignación histórica | El historial conserva la referencia y sus datos. |
| ACT-011 | Asignación | Registra AssignedByActorId y AssignedAtUtc obligatorios. |
| ACT-012 | Revocación | Registra RevokedByActorId y RevokedAtUtc obligatorios. |
| ACT-013 | Motivos de asignación/revocación | Pueden ser nulos; si se proporcionan se conservan. |
| ACT-014 | RevokedAtUtc sin RevokedByActorId o viceversa | Rechazo por validación y CHECK de base de datos. |
| ACT-015 | Dos actores HUMAN para el mismo UserId | Rechazo por índice único en los tres proveedores. |

### 6.3 Catálogos y relaciones (unitarias e integración)

| ID | Escenario | Resultado esperado |
|---|---|---|
| CAT-001 | Crear módulo | GUID y código canónico persistidos. |
| CAT-002 | Código de módulo duplicado | Rechazo por índice único. |
| CAT-003 | Código de permiso duplicado dentro del mismo módulo | Rechazo. |
| CAT-004 | Mismo código de permiso en módulos distintos | Permitido si se conserva la unicidad definida por (ModuleId, Code). |
| CAT-005 | Código de rol duplicado dentro del mismo módulo | Rechazo. |
| CAT-006 | Mismo código de rol en módulos distintos | Permitido si se conserva la unicidad definida por (ModuleId, Code). |
| CAT-007 | Relacionar rol y permiso del mismo módulo | Permitido. |
| CAT-008 | Relacionar rol y permiso de módulos distintos | Rechazo por FK compuesta. |
| CAT-009 | Relación rol-permiso duplicada | Rechazo por PK compuesta. |
| CAT-010 | Crear módulo, permiso y rol mediante el servicio administrativo | Crea GUID y persiste códigos canónicos. |
| CAT-011 | Actualizar código y metadatos de módulo, permiso y rol | Normaliza el nuevo código; conserva el GUID y actualiza los datos descriptivos. |
| CAT-012 | Activar/desactivar módulo, permiso y rol | Persiste `IsActive`; no elimina filas ni asignaciones. |
| CAT-013 | Añadir permiso de un módulo al rol del mismo módulo | Crea la relación. |
| CAT-014 | Añadir permiso de otro módulo | Rechaza con `AuthCatalogModuleMismatchException`. |
| CAT-015 | Añadir dos veces la misma relación | Rechaza con `AuthCatalogRelationshipAlreadyExistsException`. |
| CAT-016 | Retirar relación rol-permiso | Elimina únicamente la relación; conserva módulo, permiso, rol y asignaciones. |
| CAT-017 | Retirar una relación inexistente | Rechaza con `AuthCatalogRelationshipUnavailableException`. |
| CAT-018 | Código inválido o acentuado desde el servicio | Rechazo antes de persistir. |
| CAT-019 | Código duplicado de módulo | Rechazo por índice único en el proveedor. |
| CAT-020 | Actor SERVICE activo y autenticado por el host | Puede ejecutar operaciones de catálogo; no se usa un ActorId de la petición. |
| CAT-021 | Actor HUMAN sin permiso administrativo | Rechazo; se consulta el permiso requerido en el tenant actual. |
| CAT-022 | Actor HUMAN con rol `AUTH.ADMIN` | Puede administrar catálogos según sus permisos persistidos. |
| CAT-023 | Actor inexistente, inactivo o SYSTEM desde el servicio público | Rechazo como actor no disponible. |
| CAT-024 | Intento de borrado físico de módulo, permiso o rol por API | No existe operación pública de borrado; se usa desactivación. |
| CAT-025 | Listar módulos | Devuelve todos, incluidos los inactivos, ordenados por código. |
| CAT-026 | Consultar un módulo por GUID | Devuelve su ficha o rechaza si no existe. |
| CAT-027 | Listar permisos de un módulo | Devuelve activos e inactivos, ordenados por código. |
| CAT-028 | Listar roles de un módulo | Devuelve activos e inactivos, ordenados por código. |
| CAT-029 | Listar permisos asociados a un rol | Devuelve las relaciones y el estado de cada permiso, incluidos los inactivos. |
| CAT-030 | Consultas por actor HUMAN | Requieren el permiso administrativo correspondiente en el tenant autenticado. |

### 6.4 Asignaciones, unicidad e historial (unitarias e integración)

| ID | Escenario | Resultado esperado |
|---|---|---|
| ASG-001 | Asignar rol a usuario miembro del tenant | Inserción correcta. |
| ASG-002 | Asignar rol a usuario sin pertenencia al tenant | Rechazo por FK compuesta. |
| ASG-003 | Segunda asignación no revocada del mismo UserId/TenantId/RoleId | Rechazo por unicidad. |
| ASG-004 | Primera asignación expirada pero no revocada; intentar otra | Rechazo; la expiración no libera la unicidad. |
| ASG-005 | Revocar asignación anterior y conceder de nuevo | Nueva fila con GUID diferente. |
| ASG-006 | Reasignación tras revocación | Ambas filas históricas permanecen. |
| ASG-007 | Asignaciones de roles distintos para mismo usuario/tenant | Permitidas. |
| ASG-008 | Mismo rol para mismo usuario en tenants distintos | Permitido como filas independientes. |
| ASG-009 | Actor de asignación inexistente | Rechazo por FK. |
| ASG-010 | Actor de revocación inexistente | Rechazo por FK. |
| ASG-011 | Dos inserciones concurrentes de la misma asignación | Como máximo una confirma; la otra falla por restricción de BD. |
| ASG-012 | Intento de reactivar fila revocada | No existe operación de reactivación; se exige nueva fila. |
| ASG-013 | Intento de borrado por API de Auth | No existe operación pública de borrado. |
| ASG-014 | Borrado SQL directo de una asignación histórica | Debe quedar impedido por la protección persistente que se defina y valide por proveedor. |

### 6.5 Resolución de autorización (unitarias e integración)

| ID | Escenario | Resultado esperado |
|---|---|---|
| AUT-001 | Asignación activa con permiso requerido | Autoriza. |
| AUT-002 | Asignación revocada con permiso requerido | Deniega. |
| AUT-003 | Asignación sin expiración | No expira por tiempo. |
| AUT-004 | Instante UTC anterior a ExpiresAtUtc | Sigue vigente. |
| AUT-005 | Instante UTC exactamente igual a ExpiresAtUtc | Deniega. |
| AUT-006 | Instante UTC posterior a ExpiresAtUtc | Deniega. |
| AUT-007 | Dos roles activos aportan permisos distintos | La unión contiene ambos permisos. |
| AUT-008 | Un rol concede y otro no contiene el permiso | Autoriza por la unión. |
| AUT-009 | Ningún rol activo contiene el permiso | Deniega. |
| AUT-010 | Solo un rol revocado contiene el permiso | Deniega. |
| AUT-011 | Solo un rol expirado contiene el permiso | Deniega. |
| AUT-012 | Rol de otro módulo contiene el permiso | No influye en la decisión. |
| AUT-013 | Asignación de otro tenant contiene el permiso | No influye en la decisión. |
| AUT-014 | Usuario no pertenece al tenant | Deniega. |
| AUT-015 | Módulo desconocido | Deniega. |
| AUT-016 | Permiso desconocido o perteneciente a otro módulo | Deniega. |
| AUT-017 | Tenant explícito distinto de ITenantContext | Deniega; no permite eludir el contexto. |
| AUT-018 | Evaluación temporal | Lee IClock una sola vez por evaluación. |
| AUT-019 | Cancelación durante consulta | Propaga la cancelación. |
| AUT-020 | Error de persistencia | No se convierte en autorización positiva ni se silencia. |
| AUT-021 | Revocar entre dos evaluaciones consecutivas | La segunda evaluación deniega; no existe caché positiva. |
| AUT-022 | Expirar entre dos evaluaciones consecutivas | La segunda evaluación deniega. |

### 6.6 Integración JWT/host

| ID | Escenario | Resultado esperado |
|---|---|---|
| JWT-001 | JWT criptográficamente válido con claims de permiso, pero asignación revocada | El host consulta Auth y deniega. |
| JWT-002 | JWT anterior a la expiración de asignación | La evaluación posterior al vencimiento deniega. |
| JWT-003 | JWT contiene rol/permisos sin asignación persistida vigente | Los claims no conceden acceso. |
| JWT-004 | Auth/persistencia no disponible | El host falla cerrado y deniega. |
| JWT-005 | Cambio de tenant con JWT/contexto nuevo | Auth resuelve únicamente las asignaciones del tenant autenticado. |

### 6.7 Migraciones y persistencia común a los tres proveedores

Cada caso debe ejecutarse en PostgreSQL, SQL Server y MySQL, con adaptaciones de sintaxis que mantengan el mismo resultado funcional.

| ID | Escenario | Resultado esperado |
|---|---|---|
| DB-001 | Aplicar migración nueva sobre una base existente con datos Auth | Usuarios, memberships e identidades federadas se conservan. |
| DB-002 | Aplicar migración desde base vacía | Se crean todas las tablas, índices, FK y CHECK previstos. |
| DB-003 | Tipos GUID | Coinciden con las convenciones existentes de cada proveedor. |
| DB-004 | Restricción de códigos | La base rechaza código vacío, minúsculas persistidas, acentos y símbolos no permitidos. |
| DB-005 | Unicidad de códigos | Las colisiones canónicas se rechazan. |
| DB-006 | FK compuesta de rol-permiso | Impide asociaciones entre módulos distintos. |
| DB-007 | FK compuesta de asignación a membership | Impide asignar un rol en un tenant sin pertenencia. |
| DB-008 | FK de asignación a actor | Impide actor inexistente. |
| DB-009 | CHECK de revocación | Actor y fecha de revocación tienen nulabilidad emparejada. |
| DB-010 | Unicidad no revocada | Solo una asignación no revocada por usuario/tenant/rol. |
| DB-011 | Expirada pero no revocada | Sigue bloqueando otra asignación. |
| DB-012 | Revocada y nueva asignación | Permite la nueva fila con otro GUID y conserva la anterior. |
| DB-013 | Inserciones concurrentes | La restricción de base de datos resuelve la carrera. |
| DB-014 | Round-trip UTC | Fechas conservan el instante y precisión esperados. |
| DB-015 | Actor HUMAN único por usuario | No se pueden crear dos actores HUMAN para el mismo UserId. |
| DB-016 | Actor SYSTEM reservado | Existe una sola identidad interna AUTH.SYSTEM. |
| DB-017 | Restricción de borrado histórico | No se puede eliminar físicamente una asignación histórica. |
| DB-018 | Reaplicar/consultar historial tras migración | Todas las filas y relaciones históricas siguen legibles. |
| DB-019 | Backfill de usuarios Auth existentes | Cada usuario anterior a RBAC obtiene exactamente un actor HUMAN con ActorId = UserId; no se pierde ni modifica la identidad existente. |
| DB-020 | Alta de usuario posterior a la migración | El usuario y su actor HUMAN se guardan en la misma transacción. |

### 6.8 Pruebas específicas por proveedor

| ID | Proveedor | Escenario | Resultado esperado |
|---|---|---|---|
| PG-001 | PostgreSQL | Índice parcial con filtro RevokedAtUtc IS NULL | Unicidad equivalente a la regla funcional. |
| PG-002 | PostgreSQL | CHECK regex y colación de códigos | Solo códigos canónicos válidos. |
| PG-003 | PostgreSQL | Schema Auth y timestamptz | Tablas en Auth y round-trip UTC correcto. |
| PG-004 | PostgreSQL | Índice parcial único de AuthActor.UserId IS NOT NULL | Como máximo un actor HUMAN por usuario. |
| SQL-001 | SQL Server | Índice único filtrado | Unicidad equivalente a la regla funcional. |
| SQL-002 | SQL Server | CHECK con colación binaria | Solo códigos canónicos válidos, sin dependencia de colación case-insensitive. |
| SQL-003 | SQL Server | Schema Auth y datetimeoffset UTC | Tablas en Auth y round-trip UTC correcto. |
| SQL-004 | SQL Server | Índice único filtrado de AuthActor.UserId IS NOT NULL | Como máximo un actor HUMAN por usuario; múltiples SERVICE/SYSTEM sin UserId. |
| MY-001 | MySQL 8.4 | Columna generada nullable e índice único compuesto | Reproduce el filtro RevokedAtUtc IS NULL. |
| MY-002 | MySQL 8.4 | CHECK REGEXP_LIKE sensible a mayúsculas | Solo códigos canónicos válidos. |
| MY-003 | MySQL 8.4 | DATETIME(6) con convención UTC | Round-trip sin desplazamiento de zona horaria. |
| MY-004 | MySQL 8.4 | Ubicación de tablas | Tablas en la base configurada; no se crea ni se presupone schema Auth. |
| MY-005 | MySQL 8.4 | Migración EF Core con MySql.EntityFrameworkCore 10.0.12 | SQL generado y ejecutado correctamente para columna generada, índices y CHECK. |
| MY-006 | MySQL 8.4 | Índice UNIQUE nullable de AuthActor.UserId | Como máximo un actor HUMAN por usuario y múltiples filas con UserId NULL. |

## 7. Orden TDD y estado de ejecución

1. **TEST:** crear primero pruebas unitarias y de integración; no modificar producción antes de disponer de un fallo reproducible.
2. **RED:** ejecutar y verificar el fallo real que demuestra la ausencia de la funcionalidad.
3. **Source:** implementar el mínimo código necesario una vez comprobado RED.
4. **GREEN:** ejecutar las pruebas y corregir hasta superarlas.
5. **Coverage:** medir cobertura y completar escenarios pendientes.
6. PR hacia `Develop`; commit, push y merge requieren autorización independiente.

Se añadieron `AuthAuthorizationResolutionIntegrationTests` en los proyectos PostgreSQL, SQL Server y MySQL. El escenario común verifica AUT-005 y AUT-007–AUT-014: límite exacto de expiración, unión de permisos de varios roles, ausencia de concesión, exclusión de asignaciones revocadas/expiradas, aislamiento de módulo y tenant, y pertenencia al tenant. La prueba pasó en los tres proveedores: PostgreSQL 1/1, SQL Server 1/1 y MySQL 1/1. No requirió cambios en código de producción.

El mismo escenario de integración se amplió para AUT-017–AUT-022: discrepancia entre tenant explícito y `ITenantContext` (denegación antes de consultar reloj/BD), una única lectura de `IClock.UtcNow`, propagación de cancelación, propagación de errores reales del proveedor de base de datos (incluido el `DbException` interno cuando EF Core lo envuelve en su excepción de reintentos), revocación efectiva entre dos evaluaciones y expiración efectiva en la segunda evaluación. Resultado tras la última ejecución: PostgreSQL 1/1, SQL Server 1/1 y MySQL 1/1. Estos escenarios no han requerido cambios de producción; el servicio ya cumple el contrato. El caso AUT-020 fuerza un endpoint local no disponible y verifica la excepción del proveedor en la cadena de excepciones, sin permitir que el error se convierta en autorización positiva.
Se completaron AUT-015–AUT-016 en las pruebas de integración de los tres proveedores. AUT-015 verifica que un módulo desconocido deniega aunque el permiso exista en otro módulo. AUT-016 verifica por separado un permiso desconocido y un permiso existente que pertenece a otro módulo; ambos deniegan. Resultado: PostgreSQL 1/1, SQL Server 1/1 y MySQL 1/1. Las pruebas pasaron con la implementación existente, por lo que no hubo un fallo RED funcional ni fue necesario modificar código de producción.
Se amplió la validación de persistencia de asignaciones. Los tests `RoleAssignment_EnforcesActiveUniquenessAndPermanentHistory` ya cubrían ASG-004–ASG-006/DB-011–DB-012: una asignación expirada pero no revocada bloquea una segunda concesión; después de revocar explícitamente la fila histórica, se permite una nueva asignación con GUID distinto y ambas filas permanecen. Se añadió `RoleAssignment_ConcurrentDuplicateInsertionsAllowExactlyOneCommit` en los tres proveedores para ASG-003 y ASG-011/DB-010 y DB-013: dos `AuthDbContext` independientes intentan insertar simultáneamente la misma tupla `(UserId, TenantId, RoleId)`; exactamente una transacción confirma, la otra recibe `DbUpdateException`, y la consulta posterior confirma una única fila. Resultados de las pruebas nuevas: PostgreSQL 1/1, SQL Server 1/1 y MySQL 1/1. Resultados de la prueba de expiración/revocación/historial: PostgreSQL 1/1, SQL Server 1/1 y MySQL 1/1. Las restricciones existentes de base de datos han superado estas pruebas; no se ha modificado código de producción.

En esta ejecución se verificó RED real para el contrato de `IAuthCatalogAdministrationService` (2 fallos porque el contrato y su implementación aún no existían). Tras implementar el servicio, los dos tests contractuales quedaron en GREEN. Se añadieron pruebas de integración de creación, actualización de metadatos, activación/desactivación, relaciones del mismo módulo, rechazo de relaciones cruzadas/duplicadas, validación de códigos, duplicidad de códigos y autorización por actor SERVICE/HUMAN/SYSTEM.

Última ejecución completa: **176 pruebas unitarias**, **49 PostgreSQL**, **48 SQL Server** y **47 MySQL**; las 320 pruebas finalizaron sin fallos. Después de añadir comprobaciones de consultas que incluyen elementos inactivos, se reejecutaron las 4 pruebas de administración del catálogo en cada proveedor y las 12 finalizaron sin fallos. `dotnet build KUKULCAN.SharedKernel.Auth.slnx -c Release --no-restore` finalizó con 0 advertencias y 0 errores. La cobertura global todavía no se ha medido.


Se completó DB-017 verificando directamente las protecciones persistentes de inmutabilidad en los tres proveedores. Las pruebas existentes de persistencia de asignaciones ahora intentan modificar `AssignmentReason` antes de la revocación y `RevocationReason` después de la revocación; ambas operaciones deben ser rechazadas por el trigger. También se conserva la comprobación de borrado SQL directo sobre una asignación revocada, que debe fallar y dejar intactas ambas filas históricas. La transición inicial de revocación continúa permitida y se comprueba por la misma prueba antes de intentar modificar el historial. Resultados: PostgreSQL 1/1, SQL Server 1/1 y MySQL 1/1. No se necesitaron cambios de producción: los triggers existentes satisfacen estos escenarios. La garantía cubre las operaciones DML ordinarias y no pretende resistir a administradores privilegiados que puedan deshabilitar triggers o alterar el esquema, conforme a D-18.


Se completaron DB-018, DB-019 y DB-020 mediante `AuthRbacMigrationLifecycleIntegrationTests` en PostgreSQL, SQL Server y MySQL. DB-018 crea una asignación revocada con sus referencias a usuario, tenant, rol y actores, reaplica `MigrateAsync()` sin cambios pendientes y confirma que todos los datos de historial y revocación siguen siendo consultables. DB-019 aplica primero las migraciones anteriores a RBAC, inserta dos usuarios heredados, aplica la migración RBAC y verifica que ambos usuarios conservan correo e identidad (incluido el hash) y reciben exactamente un actor HUMAN cada uno con `ActorId = UserId`. DB-020 verifica que un alta ordinaria crea usuario y actor HUMAN en el mismo `SaveChangesAsync`; además provoca un conflicto de unicidad al insertar el actor y comprueba desde otro contexto que el usuario no queda persistido, demostrando el rollback atómico. Resultados finales: PostgreSQL 3/3, SQL Server 3/3 y MySQL 3/3 (9/9). Para MySQL, cada escenario usa un contenedor desechable y una base propia, sin requerir privilegios de creación de bases de datos en la instancia compartida. Los tres criterios pasan con el comportamiento actual de EF Core y las migraciones existentes; no se modificó código de producción.

## 8. Decisiones cerradas para la especificación técnica

**D-15. Formato de códigos:** longitud máxima 128; gramática `^[A-Z]+(?:_[A-Z]+)*(?:\.[A-Z]+(?:_[A-Z]+)*)*$`; normalización centralizada en Auth; no se transliteran acentos.

**D-16. Desactivación de catálogos:** `IsActive` en módulos, permisos y roles. Un módulo inactivo bloquea toda autorización de su ámbito; un permiso inactivo no concede acceso; un rol inactivo no concede permisos ni admite nuevas asignaciones. La reactivación no altera el historial; solo vuelve a hacer evaluables asignaciones no revocadas y no expiradas.

**D-17. Administración RBAC:** permisos administrativos del módulo global `AUTH`: `AUTH.MODULE.MANAGE`, `AUTH.PERMISSION.MANAGE`, `AUTH.ROLE.MANAGE`, `AUTH.ROLE_ASSIGNMENT.READ`, `AUTH.ROLE_ASSIGNMENT.ASSIGN` y `AUTH.ROLE_ASSIGNMENT.REVOKE`. La administración de asignaciones está limitada al tenant autenticado. Un actor humano necesita el permiso de operación y solo puede delegar permisos que él mismo posee. Un actor SERVICE debe proceder de un contexto confiable autenticado por el host; la biblioteca no acepta ActorId libre de la petición. El actor SYSTEM queda reservado a operaciones internas.

**D-18. Protección del historial:** FK restrictivas, sin borrado físico mediante API, permisos mínimos de base de datos y triggers por proveedor. El trigger rechaza DELETE y cambios de los datos originales; permite una única transición de revocación, con actor y fecha. No es una garantía contra administradores privilegiados capaces de deshabilitar triggers o alterar el esquema.

**D-19. Errores:** `IsAuthorizedAsync` devuelve `false` ante denegación ordinaria y discrepancia de tenant; GUID vacíos/códigos inválidos generan `ArgumentException`/`ArgumentNullException`; cancelación e infraestructura se propagan. Las operaciones administrativas utilizan excepciones tipadas para actor no disponible, falta de pertenencia, rol no disponible, denegación, tenant incorrecto, asignación inexistente o ya revocada. Los conflictos de unicidad se originan en la base de datos.

## 9. Estado de cambios

La implementación inicial incluye `AuthCodeNormalizer`, entidades RBAC y `AuthActorEntity`, resolución de autorización persistida sin caché positiva, servicio de asignación/revocación auditada, restricciones relacionales y migraciones incrementales para PostgreSQL, SQL Server y MySQL. Las migraciones crean el módulo `AUTH`, sus seis permisos administrativos, el rol `AUTH.ADMIN` y el actor `AUTH.SYSTEM`; el rol administrativo no se asigna automáticamente a usuarios.

Última ejecución completa previa a las nuevas pruebas de resolución: **176 unitarias**, **49 PostgreSQL**, **48 SQL Server** y **47 MySQL**, todas superadas. Las nuevas pruebas AUT-005 y AUT-007–AUT-014 también han pasado individualmente en los tres proveedores (1/1 por proveedor). `dotnet build KUKULCAN.SharedKernel.Auth.slnx -c Release --no-restore` terminó con 0 advertencias y 0 errores. `git diff --check` no detectó errores de whitespace.

Pendiente: completar los escenarios JWT, migraciones y persistencia todavía no verificados en esta fase; medir cobertura global; revisar la migración incremental con datos Auth preexistentes y validar despliegue MySQL con binary logging. La administración del catálogo implementada cubre consultas/listados, alta, actualización de códigos y metadatos, activación/desactivación y gestión de relaciones rol-permiso. Las consultas incluyen entradas inactivas para permitir su administración; se protegen con el permiso de gestión correspondiente. Los códigos pueden cambiar mediante las operaciones de actualización, siempre normalizados por Auth; los GUID permanecen estables. No se ha realizado commit, push, PR ni merge.
