# Common password list

`common-passwords.txt` is derived from SecLists
(`Passwords/Common-Credentials/100k-most-used-passwords-NCSC.txt`, https://github.com/danielmiessler/SecLists),
MIT License, Copyright (c) 2018 Daniel Miessler.

Derivation (AUTH-001.BR-01): Unicode NFC, lower case, deduplicated, and only entries with 10–128 characters are kept,
because shorter passwords are already rejected by the length rule. No network call is made at runtime.
