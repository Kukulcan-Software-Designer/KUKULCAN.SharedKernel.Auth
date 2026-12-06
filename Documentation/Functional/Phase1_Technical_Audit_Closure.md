# Fase 1 — Revisión de seguridad operativa y cierre técnico

**Fecha:** 2026-12-05  
**Repositorio:** `KUKULCAN.SharedKernel.Auth`  
**Rama auditada:** `FEATURES/Business-Roles-Permissions-RBAC-JWT-Claims`  
**Commit auditado:** `cbea31136dc5ee3dab9e91fe85c93a92ce1705f8`

## 1. Alcance

Esta revisión completa la inspección estática de la configuración de los tres proveedores de persistencia y documenta los resultados de seguridad operativa relacionados con:

- Privilegios de las cuentas utilizadas por las pruebas.
- Cifrado de las conexiones y validación de certificados.
- Almacenamiento y exposición de credenciales.
- Estado del repositorio y límites de la auditoría.

La validación de integración y el aislamiento de las bases de datos de pruebas se consideran comprobados según la validación comunicada para esta fase. Esta revisión no vuelve a ejecutar las pruebas ni altera bases de datos.

## 2. Resultados

### 2.1 Privilegios de las cuentas de integración

| Proveedor | Configuración observada | Evaluación |
|---|---|---|
| PostgreSQL | El contenedor se inicializa con `POSTGRES_USER=kukulcan` y contraseña de prueba. En la imagen oficial, el usuario indicado por `POSTGRES_USER` se crea como superusuario. | Privilegios superiores a los necesarios para validar el acceso ordinario de la aplicación. |
| SQL Server | El contenedor Testcontainers utiliza la cuenta administrativa `sa`. | Cuenta `sysadmin`; no representa una cuenta de aplicación con privilegios mínimos. |
| MySQL | El contenedor crea la base `kukulcan_auth` y el usuario `kukulcan` mediante la configuración estándar de Testcontainers/MySQL. | Cuenta de pruebas con privilegios de administración sobre la base asignada; no equivale a una cuenta de aplicación restringida a DML. |

Las credenciales literales encontradas en los tres fixtures son credenciales de contenedores efímeros de integración, no credenciales de producción. No deben reutilizarse fuera de esos contenedores.

**Conclusión:** el aislamiento de los contenedores reduce el impacto de estas cuentas privilegiadas, pero la batería actual no demuestra que la aplicación pueda operar con una cuenta de mínimo privilegio. Para esa garantía hará falta una validación específica con cuentas restringidas. Las operaciones de migración pueden requerir privilegios DDL adicionales y deben separarse de los privilegios de ejecución normal de la aplicación.

### 2.2 Cifrado de conexiones

Se observaron estas configuraciones en el código y los scripts:

- **PostgreSQL:** las cadenas generadas no especifican `SSL Mode=VerifyFull` ni certificados raíz. No se fuerza explícitamente TLS ni la validación de identidad del servidor.
- **MySQL:** las cadenas generadas no especifican un modo SSL que exija cifrado y validación del certificado. No se fuerza explícitamente TLS.
- **SQL Server:** los scripts y el cliente de configuración generan `TrustServerCertificate=True`. No se establece explícitamente `Encrypt=True` en esas cadenas y, además, se omite la validación de la cadena de confianza del certificado.

Los valores predeterminados de los controladores pueden variar según la versión y no sustituyen una política explícita y verificable.

**Conclusión:** la configuración actual no acredita una política TLS común, explícita y segura para los tres proveedores. La conexión cifrada y la validación del certificado deben configurarse y verificarse por proveedor antes de considerar cubierta esta garantía operativa.

### 2.3 Gestión de credenciales

- No se encontraron ficheros `.env`, `appsettings*.json` ni otros ficheros de secretos reales incluidos en el índice Git.
- La documentación indica que las cadenas y credenciales deben mantenerse fuera del control de versiones y suministrarse mediante variables de entorno o un gestor de secretos.
- Los scripts Linux y macOS crean `~/.config/kukulcan/database.env` con `umask 077` y aplican permisos `600`.
- El script Windows escribe el mismo fichero sin establecer ACL explícitas y persiste también la cadena en variables de entorno del usuario. La protección efectiva depende, por tanto, de las ACL heredadas del perfil y de la protección del almacén de variables de entorno de Windows.
- El cliente interactivo oculta visualmente la contraseña al introducirla y muestra únicamente si la cadena está configurada; no imprime directamente la cadena completa.

**Conclusión:** el tratamiento Linux/macOS establece permisos restrictivos explícitos. El mecanismo Windows necesita endurecimiento y verificación de ACL. Para entornos productivos se recomienda un gestor de secretos, rotación de credenciales y separación entre credenciales de migración y credenciales de ejecución.

### 2.4 Registro y exposición de información

La inspección no encontró una instrucción que registre deliberadamente la cadena de conexión completa. Sin embargo, algunos menús del cliente muestran el mensaje de la excepción interna al usuario. Los mensajes de los proveedores pueden contener detalles de infraestructura; debe evitarse que errores de conexión o autenticación expongan datos sensibles en registros compartidos.

## 3. Estado de la auditoría

| Área | Resultado |
|---|---|
| Configuración e aislamiento de las bases de datos de pruebas | Comprobados según la validación de integración comunicada |
| Aplicación de migraciones e integración de los tres proveedores | Comprobadas según la validación comunicada |
| Privilegios mínimos de las cuentas de prueba | No acreditados; se utilizan cuentas privilegiadas para los contenedores |
| TLS explícito y validación de certificados | No acreditados; configuración actual insuficiente |
| Almacenamiento de credenciales en Linux/macOS | Permisos restrictivos explícitos observados |
| Almacenamiento de credenciales en Windows | ACL no establecidas explícitamente por el script |
| Ausencia de secretos reales versionados | Sin hallazgos en los ficheros rastreados |

## 4. Acciones necesarias antes de declarar cerrada la seguridad operativa

1. Definir y verificar cuentas separadas para migraciones y ejecución normal, con los privilegios mínimos necesarios en PostgreSQL, SQL Server y MySQL.
2. Establecer TLS explícito en las cadenas de conexión de cada proveedor y validar certificados e identidad del servidor. Eliminar `TrustServerCertificate=True` de la configuración destinada a entornos seguros.
3. Endurecer el script Windows para restringir las ACL del fichero de credenciales y revisar la conveniencia de persistir cadenas completas en variables de entorno del usuario.
4. Revisar la sanitización de mensajes de excepción antes de enviarlos a logs o mostrarlos en interfaces compartidas.
5. Ejecutar verificaciones operativas contra los motores configurados para confirmar privilegios efectivos y negociación TLS; la inspección estática no acredita esos estados en servidores reales.

## 5. Límites y decisión

Esta auditoría no ha cambiado código, pruebas, migraciones, configuración de motores ni credenciales. Tampoco ha ejecutado operaciones contra bases de datos persistentes.

**La Fase 1 queda técnicamente contrastada en cuanto a modelo de persistencia, migraciones, integración y aislamiento de pruebas, pero la seguridad operativa no puede declararse completamente cerrada todavía.** Los puntos de los apartados 4.1–4.5 deben resolverse o aceptarse explícitamente como riesgos antes de dar por completada esa parte.

No se inicia el diseño ni la implementación de entidades RBAC en este documento.

## 6. Evidencia de ejecución pendiente

En el momento de esta inspección, el único contenedor de base de datos visible en Docker era `myPostgres`; no había contenedores MySQL ni SQL Server activos ni contenedores Testcontainers de esta suite en ejecución. Por ello, los privilegios efectivos y la negociación TLS de los motores no se consultaron mediante sesiones SQL activas. Las conclusiones anteriores sobre cuentas y cadenas se basan en la configuración versionada y en el comportamiento documentado de las imágenes oficiales; no deben interpretarse como una certificación runtime de servidores externos.
