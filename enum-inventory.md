# Inventario de enums

Una fila por cada `public enum` de este repositorio. El CI falla si un enum del código no tiene fila, o si una fila ya no
corresponde a ningún enum (`enum-inventory-guardrails.py`, en `codedesignplus/workflows`).

Antes de añadir una fila, el enum pasa tres pruebas. Si cumple una sola, no es un enum: es un catálogo, y se siembra.

1. Nada se bifurca sobre él.
2. La lista no es nuestra: la decide la ley, un país o un estándar.
3. Alguien de fuera del equipo podría necesitar añadir un valor.

Si sobrevive a las tres, la justificación nombra **la bifurcación concreta** que habría que escribir para añadir un valor.
Las filas `sin clasificar` son anteriores a esta regla y se revisan al trabajar en su módulo; una fila nueva no nace así.

| Enum | Solución | Clasificación | Justificación |
|---|---|---|---|
| ElectronicDocumentStatus | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | máquina de estado del documento electrónico: `ElectronicDocumentAggregate.Create` lo deja en Draft, `MarkSent` en Sent, `Validate` y `Reject` lo cierran y `Correct` devuelve un Rejected a Draft; `FindDueAsync` solo recorre Draft y Sent (pendings/663) |
| ElectronicDocumentType | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | cada tipo tiene su ruta en `AliaddoPaths` y `AlanubePaths`, su código en `Aliaddo:Documents` y `Alanube:Documents` y su forma de cuerpo en cada mapper; `DocumentContent.IsNote` exige la referencia en las notas y las deja pasar sin cupo, y `CorrectedTypeOf` dice qué tipo corrige cada nota (la nota de ajuste corrige un tiquete POS). Un tipo nuevo (documento soporte) exige su ruta en cada adaptador (pendings/663) |
| IdempotencyMode | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | `ProcessElectronicDocumentCommandHandler` busca el documento por su número antes de reenviarlo solo con LookupByNumber; Header exigiría enviar la llave en el adaptador (pendings/663) |
| IssuerEnvironment | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | `AliaddoMapper` lo envía como `mode` y solo con Habilitation manda el `testSetId`; `IssuerAggregate.StartTesting` lo fija en Habilitation y `Enable` lo rechaza (pendings/663) |
| IssuerStatus | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | máquina de estado del emisor: `IssuerAggregate.Register` lo deja en Draft, `MarkProvisioned`, `StartTesting`, `Enable` y `Suspend` lo mueven; `CanIssue` solo emite en Enabled o en Testing con set de pruebas (pendings/663) |
| NumberingMode | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | `IssueElectronicDocumentCommandHandler` y `ProcessElectronicDocumentCommandHandler` reservan el consecutivo solo con ByPlatform; con ByProvider lo lee la respuesta del proveedor (pendings/663) |
| NumberingRangeAlert | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | `NumberingRangeAggregate.CheckRunningOut` decide cada alerta por valor (números o vigencia) y la recuerda para no repetirla; una alerta nueva exige su condición ahí (pendings/663) |
| NumberingSource | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | `NumberingRangeAggregate.Reserve` e `IsUsableOn` solo consumen los rangos Platform; un rango Provider es un espejo informativo (pendings/663) |
| ProcessOutcome | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | resultado interno de una vuelta de un documento: `ProcessDueElectronicDocumentsCommandHandler` lo cuenta y `ProcessElectronicDocumentCommandHandler` distingue Stalled de Deferred según el caso; no sale del micro (pendings/663) |
| ProviderDocumentStatus | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | estado normalizado de un documento en el proveedor: `ProcessElectronicDocumentCommandHandler.ApplyAsync` valida, rechaza o deja en contingencia según el valor, y cada adaptador traduce los suyos (`AliaddoProvider.StatusOf`) (pendings/663) |
| RejectionOrigin | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | `AliaddoProvider` marca Provider para un 400/422 y Dian para `Rechazada`, y viaja en `ElectronicDocumentRejectedDomainEvent` para que el micro de origen elija su aviso (validación del proveedor o rechazo de la DIAN) (pendings/663) |
| SimulatedOutcome | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | `SimulatedProvider.SubmitAsync` y `StateOf` responden según el valor; solo existe para desarrollo y pruebas (pendings/663) |
| StatusUpdatesMode | CodeDesignPlus.Net.Microservice.ElectronicInvoicing | enum | `ProcessProviderEventCommandHandler` ignora las llamadas de un proveedor en Poll; `AliaddoProvider` lo fija con `Aliaddo:Webhooks:Enabled` (pendings/663) |
