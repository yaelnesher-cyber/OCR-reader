# Textify

ממיר טקסטים סרוקים וקבצי PDF בעברית ובאנגלית, כולל מתמטיקה ותיאור תמונות, ויוצר קובץ וורד נגיש עם כותרת לכל עמוד.

**דף ההורדה:** https://yaelnesher-cyber.github.io/OCR-reader/

מגדלאור - רואים אחרת

Windows app that turns scanned Hebrew PDFs and phone photos of pages into plain text for screen reader users (NVDA, JAWS, Narrator).
One window, keyboard only. Each page is sent to an AI vision model and the text appears page by page in a read-only text box.

Engines: Google Gemini (free tier, the user's own AI Studio key, default) or Claude (paid, the user's own Anthropic key).
Keys are stored per Windows user in %APPDATA%\Textify\settings.json, encrypted with DPAPI.
On busy servers or rate limits the app waits and retries by itself; F5 resumes from the first page not yet converted.
When done it saves "<name> - טקסט.docx" next to the source file, with each page as Heading 2.

Keys: Ctrl+O open, Ctrl+S save as Word or text, Esc stop, F5 resume, F2 settings, F1 help.

Build (from Linux or Windows, .NET 8 SDK with the Windows Desktop SDK):

    dotnet publish src/Textify -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish

tests/SmokeTest renders pages and writes sample Word/text output on any OS (no API key needed).
