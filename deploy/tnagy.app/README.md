# tnagy.app host setup

Files that live on the host, kept here so the setup can be rebuilt.

- `nginx-signchain.conf` → `/etc/nginx/sites-available/signchain` (enabled as `sites-enabled/signchain`, default site removed).
- `security-headers.conf` and `signchain-csp.conf` → `/etc/nginx/snippets/` (included by the site config).
- `www-index.html` → `/home/tamas/www/index.html`, the landing page that links to the apps (SignChain, CryptoDashboard and PollIt).

Not in the repo: the TLS certificate and key in `/etc/ssl/signchain/` (self-signed for 57.129.95.161, generated on the host), and the `www-data` membership in the `tamas` group.

Host setup, once:

```
sudo usermod -aG tamas www-data
sudo install -d -m 755 /etc/ssl/signchain
sudo openssl req -x509 -newkey rsa:2048 -nodes -keyout /etc/ssl/signchain/key.pem -out /etc/ssl/signchain/cert.pem -days 825 -subj "/CN=57.129.95.161" -addext "subjectAltName=IP:57.129.95.161"
sudo chgrp www-data /etc/ssl/signchain/key.pem && sudo chmod 640 /etc/ssl/signchain/key.pem
sudo install -d -m 755 /etc/nginx/snippets
sudo install -m 644 deploy/tnagy.app/security-headers.conf deploy/tnagy.app/signchain-csp.conf /etc/nginx/snippets/
sudo cp deploy/tnagy.app/nginx-signchain.conf /etc/nginx/sites-available/signchain
sudo ln -sfn /etc/nginx/sites-available/signchain /etc/nginx/sites-enabled/signchain
sudo rm -f /etc/nginx/sites-enabled/default
sudo nginx -t && sudo systemctl reload nginx
```
