#!/usr/bin/env python3
"""Generate the PBKDF2-SHA256 hash accepted by O2BAN AdminController."""
import base64, getpass, secrets, hashlib
password = getpass.getpass('New admin password: ')
confirm = getpass.getpass('Confirm password: ')
if not password or password != confirm:
    raise SystemExit('Passwords are empty or do not match.')
if len(password) < 14:
    raise SystemExit('Use at least 14 characters.')
iterations = 310_000
salt = secrets.token_bytes(16)
digest = hashlib.pbkdf2_hmac('sha256', password.encode('utf-8'), salt, iterations, dklen=32)
print('ADMIN_PASSWORD_HASH=' + '$'.join(['pbkdf2-sha256', str(iterations), base64.b64encode(salt).decode(), base64.b64encode(digest).decode()]))
