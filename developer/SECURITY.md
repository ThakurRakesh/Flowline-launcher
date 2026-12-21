# Security: Flowline-launcher

This file uses code from branch `main` of this repository.
The generator scanned the code and found the examples below. Each example shows where, when, why, how, a test, the impact, and the pros and cons.
All text uses ASD-STE100 Simplified Technical English.

Code files scanned: 0. Languages: no code files.

## Summary

| Item | Found | Main file |
|------|-------|-----------|
| (none) | 0 | - |

## Found in this repository

NOTE: The generator found no items of this topic in the code on this branch.

## Not used yet in this repository

| Item | Consider it when |
|------|------------------|
| AES-GCM / AES encryption | Use AES-256-GCM to encrypt stored or sensitive data. |
| Post-quantum crypto (ML-KEM / ML-DSA) | Use ML-KEM for key exchange and ML-DSA for signatures. |
| Password hashing | Use a slow hash for passwords. |
| Weak hash (MD5 / SHA1) | Do not use MD5 or SHA1 for security. |
| Secure random | Use it for tokens, keys, salts, and nonces. |
| Encrypted config values (enc:) | Use `enc:` values for each secret in config. |
| Possible hard-coded secret | Never put a secret in source code. |
| SQL built from strings | Do not build SQL with string joins or interpolation of user input. |
| Authorization | Use it on each endpoint that needs a logged-in user or a role. |
| Rate limiting | Use it on public endpoints. |
| Anti-forgery / HTTPS / HSTS | Use them on each web app. |
| CORS allows any origin | Do not allow any origin on an API with auth. |
| Secure storage (MAUI / DPAPI) | Use the OS secure store for tokens and keys on devices. |
| Integrity check (anti-tamper) | Check the app binaries at startup. |

---

## Reference (general rules)

The rules below apply to all repositories.


This file gives the security rules for this repository.
Each app must apply these rules before release.

### Encryption

1. Encrypt stored and sensitive data with AES-256-GCM.
2. Use post-quantum cryptography for key exchange and signatures: ML-KEM and ML-DSA (native .NET).
3. Hash passwords with a slow hash (Argon2id or PBKDF2 with a high iteration count).
4. Do not write your own crypto algorithm. Use the .NET `System.Security.Cryptography` types.

### Config secrets

1. Store each secret in config as AES-256-GCM ciphertext with the `enc:` prefix.
2. Supply the decryption key at runtime through an environment variable, user-secrets, or the OS keystore.
3. Do not commit the key to the repository.
4. Let `ConfigProtector` decrypt `enc:` values at startup.

WARNING: Do not commit a plain-text password, API key, or token. If you commit one by mistake, rotate it at once.

### Superadmin account

1. Seed the superadmin account from encrypted config.
2. Do not write the password in source code or in documents.

### Binary protection (DLL locks)

1. Obfuscate release builds.
2. Sign binaries with a strong name and Authenticode, or sign the APK.
3. Use NativeAOT where the platform supports it.
4. Run an integrity check (hash or signature) at startup.
5. If the check fails, stop the app and exit cleanly.

CAUTION: Do not use self-destruct or self-delete code. It can damage user devices and break store rules.

### Web and API rules

1. Validate all input on the server.
2. Use parameterized queries. Do not build SQL from strings.
3. Encode output to stop cross-site scripting (XSS).
4. Use anti-forgery tokens on forms.
5. Turn on rate limiting.
6. Add bot protection on public forms.
7. Use HTTPS only. Turn on HSTS.
8. Give each user the minimum permissions (role-based access control).
9. Do not put personal data in URLs.
10. Log security events. Do not log secrets or personal data.

### Dependencies

1. Run `dotnet list package --vulnerable` before each release.
2. Update packages that have known vulnerabilities.
3. Prefer in-house code to packages with license limits.

### Checklist

1. Sensitive data uses AES-256-GCM.
2. No secrets are in the repository.
3. Binaries are signed and checked at startup.
4. Input is validated. Queries are parameterized.
5. Rate limiting and anti-forgery are on.

