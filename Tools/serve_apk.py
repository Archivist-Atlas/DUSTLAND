import argparse
import datetime
import html
import http.server
import socket
import socketserver
from pathlib import Path

BUILDS_DIR = Path(__file__).resolve().parent.parent / "Builds"


def get_lan_ip() -> str:
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
            s.connect(("8.8.8.8", 80))
            return s.getsockname()[0]
    except OSError:
        return "127.0.0.1"


class ApkDownloadHandler(http.server.BaseHTTPRequestHandler):
    def do_GET(self) -> None:
        clean_path = self.path.split("?", 1)[0]

        if clean_path in ("/", "/index.html"):
            self._serve_index()
            return

        if clean_path.startswith("/download/"):
            filename = Path(clean_path[len("/download/"):]).name
            apk_path = BUILDS_DIR / filename
            if apk_path.is_file() and apk_path.suffix.lower() == ".apk":
                self._serve_apk(apk_path)
                return

        self.send_error(404, "Fichier introuvable")

    def _serve_index(self) -> None:
        BUILDS_DIR.mkdir(parents=True, exist_ok=True)
        apks = sorted(
            BUILDS_DIR.glob("*.apk"),
            key=lambda p: p.stat().st_mtime,
            reverse=True,
        )[:3]

        cards = []
        for apk in apks:
            stat = apk.stat()
            size_mb = stat.st_size / (1024 * 1024)
            mtime = datetime.datetime.fromtimestamp(stat.st_mtime).strftime("%d/%m/%Y %H:%M")
            safe_name = html.escape(apk.name)
            cards.append(
                f"""
                <div class="card">
                    <div class="name">{safe_name}</div>
                    <div class="meta">{size_mb:.2f} Mo &bull; compilé le {mtime}</div>
                    <a class="btn" href="/download/{safe_name}">Télécharger l'APK</a>
                </div>
                """
            )

        body_html = "\n".join(cards) if cards else '<p class="empty">Aucun APK trouvé dans Builds/.</p>'
        page = f"""<!doctype html>
<html lang="fr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>DUSTLAND — Téléchargement APK</title>
<style>
  body {{ font-family: Georgia, serif; background: #140c08; color: #f4e8d2; margin: 0; padding: 24px; }}
  .wrap {{ max-width: 520px; margin: 0 auto; }}
  h1 {{ font-size: 1.8rem; letter-spacing: 0.14em; margin-bottom: 6px; color: #e8b96a; }}
  p.sub {{ color: #c4a47c; margin-top: 0; margin-bottom: 24px; font-family: system-ui, sans-serif; font-size: 0.95rem; }}
  .card {{ background: #21140d; border: 1px solid #8a6236; border-radius: 14px; padding: 20px; margin-bottom: 16px; }}
  .name {{ font-size: 1.1rem; font-weight: 700; word-break: break-all; font-family: system-ui, sans-serif; }}
  .meta {{ color: #c4a47c; font-size: 0.9rem; margin: 6px 0 18px; font-family: system-ui, sans-serif; }}
  .btn {{ display: block; text-align: center; background: #c98a3a; color: #1a0f08; font-weight: 800; font-size: 1.05rem;
          font-family: system-ui, sans-serif; text-decoration: none; padding: 15px; border-radius: 10px; }}
  .btn:active {{ opacity: 0.85; }}
  .empty {{ color: #c4a47c; font-family: system-ui, sans-serif; }}
  .note {{ margin-top: 20px; font-size: 0.85rem; color: #b89b78; line-height: 1.5; font-family: system-ui, sans-serif; }}
</style>
</head>
<body>
  <div class="wrap">
    <h1>DUSTLAND</h1>
    <p class="sub">Serveur local de téléchargement APK (Android)</p>
    {body_html}
    <div class="note">
      Après le téléchargement, ouvrez le fichier <code>.apk</code> dans vos notifications Android
      et autorisez l'installation depuis votre navigateur si demandé.
    </div>
  </div>
</body>
</html>
"""
        data = page.encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def _serve_apk(self, apk_path: Path) -> None:
        size = apk_path.stat().st_size
        self.send_response(200)
        self.send_header("Content-Type", "application/vnd.android.package-archive")
        self.send_header("Content-Disposition", f'attachment; filename="{apk_path.name}"')
        self.send_header("Content-Length", str(size))
        self.end_headers()

        with apk_path.open("rb") as f:
            while True:
                chunk = f.read(64 * 1024)
                if not chunk:
                    break
                try:
                    self.wfile.write(chunk)
                except BrokenPipeError:
                    break


class ThreadedTCPServer(socketserver.ThreadingMixIn, socketserver.TCPServer):
    allow_reuse_address = True
    daemon_threads = True


def main() -> None:
    parser = argparse.ArgumentParser(description="Local HTTP server to download DUSTLAND Android APKs.")
    parser.add_argument("--port", type=int, default=8080, help="Port to listen on (default: 8080)")
    args = parser.parse_args()

    BUILDS_DIR.mkdir(parents=True, exist_ok=True)
    lan_ip = get_lan_ip()
    with ThreadedTCPServer(("0.0.0.0", args.port), ApkDownloadHandler) as httpd:
        print(f"DUSTLAND APK server running on http://{lan_ip}:{args.port}/ (serving {BUILDS_DIR})", flush=True)
        httpd.serve_forever()


if __name__ == "__main__":
    main()
