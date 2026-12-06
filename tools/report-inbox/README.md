# Report inbox (spiderhead.dev)

Takes the zips the launcher's **Report a problem** sends (`ProblemReport.InboxUrl`): `POST /api/cs-reports`,
`application/zip`, at most 20 MB, 6 an hour per address, kept 3 days, the whole inbox at most 2 GB. No token: the
launcher holds no secret. Reports are read on the server: `ls /var/lib/cs-reports` (zip: report.txt, info.json,
launcher.log, LogOutput.log, voice.wav).

## Deploy plan (prod: only after the owner's explicit yes)

1. Look first: `nginx -T | grep -n "server_name spiderhead.dev"` (or the site's Caddy/Docker proxy) and that port 8787 is free.
2. `install -D -m 644 report_inbox.py /opt/cs-reports/report_inbox.py`; `cp cs-reports.service /etc/systemd/system/`;
   `systemctl daemon-reload && systemctl enable --now cs-reports`.
3. Add `nginx-cs-reports.conf` (the zone into `http {}`, the location into the spiderhead.dev server), `nginx -t && systemctl reload nginx`.
   If the site sits behind another proxy (Docker, Caddy), the same location goes there instead.
4. Check: `curl -s -o /dev/null -w "%{http_code}" -X POST --data-binary @some.zip -H "Content-Type: application/zip" https://spiderhead.dev/api/cs-reports` → 201;
   a text body → 400; `ls /var/lib/cs-reports`.
5. Roll back: `systemctl disable --now cs-reports`, remove the location, reload nginx.
