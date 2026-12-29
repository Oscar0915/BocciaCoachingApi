# Imágenes en Amazon S3

Con `Storage__Bucket` definido, las imágenes nuevas se guardan en un bucket **privado** de S3 y la API
las entrega con las mismas direcciones de siempre. La app y el back office no necesitan cambios.

| Imagen | Carpeta en S3 | Cómo se entrega |
| --- | --- | --- |
| Fotos de evidencia de sesiones y bloques | `images/sessions/` | `/images/sessions/...` |
| Foto de perfil | `images/avatars/` | `/images/avatars/...` |
| Foto de equipo | `images/teams/` | `/images/teams/...` |
| Publicaciones de la comunidad | `images/feed/` | `/api/v1/feed/images/{id}` |
| Logo de entidad | `images/private/organizations/` | Dentro de la respuesta de la API |
| Firma del entrenador | `images/private/signatures/` | Solo a su dueño |
| Comprobantes de pago | `images/private/receipts/` | Solo en el back office |
| Documentos de verificación | `images/private/verifications/` | Solo en el back office; se borran al decidir |
| Adjuntos de tickets | `images/private/tickets/` | Solo al solicitante y al personal |

Lo que está en `images/private/` nunca tiene dirección directa. Para guardar una imagen nueva usa
`ImageStore`. Las imágenes anteriores no se mueven: se siguen leyendo de la base de datos o del disco.

## Permisos

Política para el rol de la instancia EC2 (cambia `NOMBRE-DEL-BUCKET`). `ListBucket` hace que una foto
que no existe responda 404 y no 403.

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": ["s3:GetObject", "s3:PutObject", "s3:DeleteObject"],
      "Resource": "arn:aws:s3:::NOMBRE-DEL-BUCKET/images/*"
    },
    {
      "Effect": "Allow",
      "Action": "s3:ListBucket",
      "Resource": "arn:aws:s3:::NOMBRE-DEL-BUCKET"
    }
  ]
}
```

La API corre en Docker: el *límite de saltos de respuesta de metadatos* de la instancia debe ser **2**;
con 1, el contenedor no puede leer las credenciales del rol. Fuera de AWS (Render) se usan
`AWS_ACCESS_KEY_ID` y `AWS_SECRET_ACCESS_KEY` de un usuario con la misma política.

## Dos ambientes con la misma base de datos

Mientras Render y AWS compartan la base de datos, los dos deben tener esta versión y el **mismo** bucket.
Si no, una foto subida en un ambiente no se verá en el otro. Al separar las bases, usa un bucket por ambiente.
