# Community level server

The game's level maker publishes levels here, and the Community levels screen lists and downloads them. It's one Python file with no dependencies: the standard library's HTTP server plus a SQLite database.

## Run it

```
python server.py
```

That serves `http://127.0.0.1:8787` and keeps the levels in `levels.db` next to the script. Options:

```
python server.py --host 0.0.0.0 --port 8080 --db /var/lib/gambetto/levels.db
```

Tests: `python -m unittest test_server`.

## Point the game at it

The game reads the address from `StreamingAssets/community_server.txt`. In a Windows build that file is `Gambetto_Data/StreamingAssets/community_server.txt`, so you can change it without rebuilding. When the file is missing, the game uses `http://localhost:8787`.

## Hosting it on your own server

- Put it behind a reverse proxy (nginx, Caddy) that adds HTTPS, and have Python listen only on `127.0.0.1`. The game allows plain HTTP for now, so local testing works. Once your server has HTTPS, switch *Player Settings → Allow downloads over HTTP* back to *Not allowed*.
- Run it as a service (systemd, or a container) so it restarts on reboot.
- Back up the database file.
- It keeps the publish rate limit (6 levels a minute per IP address) in memory. If you put it behind a proxy, every request seems to come from the proxy, so either read the client address from `X-Forwarded-For` or rate-limit in the proxy.
- To take a level down: `UPDATE levels SET hidden = 1 WHERE code = 'ABC123';` in `sqlite3 levels.db`.

## API

| Method | Path | Does |
| --- | --- | --- |
| GET | `/api/health` | `{"ok": true}` |
| GET | `/api/levels?sort=new\|top\|played&q=text&limit=50` | Lists levels, without their grids |
| GET | `/api/levels/<code>` | One level, with its `rows` |
| POST | `/api/levels` | Publishes `{name, author, rows, tested}`, returns `{code}` |
| POST | `/api/levels/<code>/play` | Counts a play |
| POST | `/api/levels/<code>/complete` | Counts a win |
| POST | `/api/levels/<code>/like` | Counts a like |

A level's `rows` go top to bottom, one string per row, with cells separated by commas. They use the same symbols as the game's level CSV files (see `Docs/guideCSV.md`), without the ring of pits around the room: the game adds it. The server checks every level before saving it:
- sizes from 4 to 16;
- only known symbols;
- exactly one start and one exit;
- at most one key;
- no doors without a key;
- `tested: true`, which the game only sends after you beat the level in a test.

Errors come back as `{"error": "..."}` with status 400, 404 or 429.
