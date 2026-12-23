// Private signing keys kept in local storage, encrypted with a passphrase.
//
// Each key is stored under "signchain.key.<fingerprint>" as a JSON box:
//   { "v": 1, "kdf": "PBKDF2-SHA256", "iterations": n, "salt": b64, "iv": b64, "ct": b64 }
// The encryption key is derived from the passphrase with PBKDF2-SHA256 and used with AES-256-GCM. The fingerprint is
// the GCM "additional data", so a box cannot be moved under another fingerprint without failing to decrypt.
// The plaintext is the key's .signkey text. Without the passphrase, a stored box is only random-looking bytes.
(() => {
    "use strict";

    const keyPrefix = "signchain.key.";
    const boxVersion = 1;
    const kdfName = "PBKDF2-SHA256";
    const iterations = 600000;   // OWASP's 2023 minimum for PBKDF2-HMAC-SHA256
    const minIterations = 600000; // a stored box may not ask for fewer
    const encoder = new TextEncoder();
    const decoder = new TextDecoder();

    const toBase64 = (bytes) => {
        let binary = "";
        for (const byte of bytes) {
            binary += String.fromCharCode(byte);
        }
        return btoa(binary);
    };
    const fromBase64 = (text) => Uint8Array.from(atob(text), (c) => c.charCodeAt(0));

    const deriveKey = async (passphrase, salt, rounds) => {
        const material = await crypto.subtle.importKey("raw", encoder.encode(passphrase), "PBKDF2", false, ["deriveKey"]);
        return crypto.subtle.deriveKey(
            { name: "PBKDF2", salt, iterations: rounds, hash: "SHA-256" },
            material,
            { name: "AES-GCM", length: 256 },
            false,
            ["encrypt", "decrypt"]);
    };

    // Encrypts a key file's text. Returns the box as a string for local storage.
    window.signchainKeyEncrypt = async (passphrase, fingerprint, text) => {
        const salt = crypto.getRandomValues(new Uint8Array(16));
        const iv = crypto.getRandomValues(new Uint8Array(12));
        const key = await deriveKey(passphrase, salt, iterations);
        const additionalData = encoder.encode(fingerprint);
        const ciphertext = new Uint8Array(
            await crypto.subtle.encrypt({ name: "AES-GCM", iv, additionalData }, key, encoder.encode(text)));
        return JSON.stringify({
            v: boxVersion,
            kdf: kdfName,
            iterations,
            salt: toBase64(salt),
            iv: toBase64(iv),
            ct: toBase64(ciphertext),
        });
    };

    // Decrypts a stored box. Returns the key file's text, or null when the passphrase is wrong or the box was altered.
    window.signchainKeyDecrypt = async (passphrase, fingerprint, stored) => {
        const box = JSON.parse(stored);
        if (box.v !== boxVersion || box.kdf !== kdfName || !Number.isInteger(box.iterations) || box.iterations < minIterations) {
            throw new Error("Unsupported key format.");
        }
        const key = await deriveKey(passphrase, fromBase64(box.salt), box.iterations);
        try {
            const plain = await crypto.subtle.decrypt(
                { name: "AES-GCM", iv: fromBase64(box.iv), additionalData: encoder.encode(fingerprint) },
                key,
                fromBase64(box.ct));
            return decoder.decode(plain);
        } catch {
            return null;
        }
    };

    // The stored text as it is: a box, or a key file written by an earlier version of the app.
    window.signchainKeyGet = (fingerprint) => localStorage.getItem(keyPrefix + fingerprint);
    window.signchainKeySet = (fingerprint, stored) => localStorage.setItem(keyPrefix + fingerprint, stored);
    window.signchainKeyRemove = (fingerprint) => localStorage.removeItem(keyPrefix + fingerprint);
    window.signchainKeysList = () =>
        Object.keys(localStorage)
            .filter((name) => name.startsWith(keyPrefix))
            .map((name) => name.slice(keyPrefix.length))
            .sort();
})();
