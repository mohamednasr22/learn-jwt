import { Injectable } from '@angular/core';

/**
 * DPoP (Demonstration of Proof-of-Possession) — RFC 9449.
 *
 * Generates an ECDSA P-256 key pair once per session and creates a fresh DPoP proof JWT
 * for every HTTP request. The server binds the access token to the public key so a stolen
 * token is useless without the private key (which never leaves this browser tab's memory).
 */
@Injectable({ providedIn: 'root' })
export class DPopService {
  private keyPair: CryptoKeyPair | null = null;
  private publicJwk: JsonWebKey | null = null;

  async createProof(method: string, url: string, accessToken?: string): Promise<string> {
    const { keyPair, publicJwk } = await this.getOrCreateKeyPair();

    const header = {
      typ: 'dpop+jwt',
      alg: 'ES256',
      jwk: { kty: publicJwk.kty, crv: publicJwk.crv, x: publicJwk.x, y: publicJwk.y },
    };

    const payload: Record<string, unknown> = {
      jti: crypto.randomUUID(),
      htm: method.toUpperCase(),
      htu: stripQueryAndFragment(url),
      iat: Math.floor(Date.now() / 1000),
    };

    if (accessToken) {
      payload['ath'] = await sha256Base64url(accessToken);
    }

    const headerB64 = toBase64url(JSON.stringify(header));
    const payloadB64 = toBase64url(JSON.stringify(payload));
    const signingInput = new TextEncoder().encode(`${headerB64}.${payloadB64}`);

    const signature = await crypto.subtle.sign(
      { name: 'ECDSA', hash: 'SHA-256' },
      keyPair.privateKey,
      signingInput,
    );

    return `${headerB64}.${payloadB64}.${arrayBufferToBase64url(signature)}`;
  }

  private async getOrCreateKeyPair(): Promise<{ keyPair: CryptoKeyPair; publicJwk: JsonWebKey }> {
    if (!this.keyPair || !this.publicJwk) {
      this.keyPair = await crypto.subtle.generateKey(
        { name: 'ECDSA', namedCurve: 'P-256' },
        false,
        ['sign', 'verify'],
      );
      this.publicJwk = await crypto.subtle.exportKey('jwk', this.keyPair.publicKey);
    }
    return { keyPair: this.keyPair, publicJwk: this.publicJwk };
  }
}

function stripQueryAndFragment(url: string): string {
  try {
    const u = new URL(url);
    return `${u.origin}${u.pathname}`;
  } catch {
    return url;
  }
}

async function sha256Base64url(text: string): Promise<string> {
  const hash = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return arrayBufferToBase64url(hash);
}

function toBase64url(str: string): string {
  const bytes = new TextEncoder().encode(str);
  return arrayBufferToBase64url(bytes.buffer);
}

function arrayBufferToBase64url(buffer: ArrayBuffer): string {
  const bytes = new Uint8Array(buffer);
  let binary = '';
  for (const b of bytes) binary += String.fromCharCode(b);
  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}
