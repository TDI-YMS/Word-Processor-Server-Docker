# Word Processor Server

YMS's server for the Syncfusion Word editor (Document Editor), built on Syncfusion's Word Processor server
sample. It converts documents from what each request carries: it keeps no files, reads nothing from disk and fetches
no addresses. The YMS API stores the documents.

## Routes

All under `/api/documenteditor/`.

| Route | Called by | What it does |
| --- | --- | --- |
| `Import` | The browser (`FileViewerDocx.tsx`) | A Word file in (form field `files`), the editor's document (SFDT) out |
| `Export` | The browser | A .docx in (`files`), the format `filename` asks for out |
| `Convert` | The YMS API only | SFDT as the request body in, a .docx out. Not offered to browsers: CORS refuses it, and the proxies should route only `Import` and `Export` |
| `SpellCheck`, `SpellCheckByPage`, `SystemClipboard`, `RestrictEditing` | The editor, only when it is given a `serviceUrl` | Syncfusion's standard helpers |

`GET /health` answers `ok`, for container health checks.

## Configuration

| Variable | Meaning |
| --- | --- |
| `SYNCFUSION_LICENSE_KEY` | The licence key. It must be for Syncfusion version 24, the version this server and the frontend use; without a valid key, Syncfusion may add an evaluation notice to documents |
| `SPELLCHECK_DICTIONARY_PATH`, `SPELLCHECK_JSON_FILENAME`, `SPELLCHECK_CACHE_COUNT` | Spell check dictionaries; the defaults use `Data/dict` |
| `ASPNETCORE_HTTP_PORTS` | The port, `80` by default |

The container runs as the non-root `app` user and needs no volume.

The Syncfusion packages are pinned to 24.1.46, the version the earlier image (built with unpinned packages in January
2024) was using, in the same major version as the frontend's `@syncfusion/ej2-react-documenteditor`. Moving to a
newer major version means a new licence key and the frontend's packages too.

## Run locally

```powershell
docker compose up --build
```

The server answers on http://localhost:8081.
