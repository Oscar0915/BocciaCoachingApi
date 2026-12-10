# Herramientas del catálogo geográfico

Scripts para mantener `BocciaCoaching/Data/Geo/geo-catalog.json` (países ISO 3166-1, primer nivel ISO 3166-2 y municipios). Solo necesitan Python 3.10 o superior, sin paquetes extra.

## Validar

```bash
python3 tools/geo/validate.py
```

Revisa todo el catálogo y sale con error si algo falla:

- Códigos de país, subdivisión y municipio únicos.
- Formato de códigos: CO 5 dígitos, BR 7, AR 8; el resto `XX` + 3 a 6 dígitos y el mismo largo dentro del país.
- Todo código de municipio lo reconoce la app (`geo_service.dart`).
- Cada municipio apunta a una subdivisión existente del país correcto.
- No hay nombres repetidos dentro de una subdivisión; los homónimos llevan paréntesis.
- Toda subdivisión de un país con municipios tiene al menos uno, salvo las de `_emptySubdivisions`.
- `hasMunicipalities`, `municipalityLabel` y la fuente en `sources.municipalities` están completos.
- La cantidad por país coincide con `expected.json`.

## Agregar un país

1. Copia `countries/_template.py` como `countries/<cc>.py`, por ejemplo `ec.py`.
2. En el docstring anota la fuente oficial y el comando para descargarla.
3. Prueba sin guardar:

   ```bash
   python3 tools/geo/build.py EC --sources /tmp/geo-fuentes
   ```

   Muestra cuántos municipios quedan por subdivisión y cuáles llevan paréntesis.
4. Guarda con `--write`. Esto actualiza el catálogo, sube la versión (`AAAA-MM.N`) y suma la fila en `expected.json`.
5. Agrega la fila del país en `tests/BocciaCoaching.Tests/GeoCatalogLatamTests.cs` (total, un código de ejemplo y una ciudad).
6. Si hacen falta alias de subdivisión (nombres comunes o antiguos), agrégalos en `SubdivisionAliases` de `GeoCatalog.cs`.

El código oficial de cada subdivisión va en `official`, con el nombre del instituto en `officialSource`. La API ya lo usa para reconocer la subdivisión y el back office lo muestra, así que un país nuevo no requiere cambios de código.

## Reglas de nombres

- Nombre oficial con tildes y mayúsculas normales.
- Sin prefijos administrativos.
- Cuando la ciudad conocida se llama distinto al municipio: `Benito Juárez (Cancún)`.
- Homónimos en la misma subdivisión: `Huallanca (Bolognesi)`.
- Los códigos ya publicados no se cambian, porque están guardados en la base de datos.
