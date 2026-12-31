/** The calculations behind the simulation page. All of it runs in the browser. */

// ---- Bytes

export const toHex = (bytes: Uint8Array) => Array.from(bytes, (b) => b.toString(16).padStart(2, '0')).join('');
export const encode = (text: string) => new Uint8Array(new TextEncoder().encode(text));

export type HashName = 'SHA-1' | 'SHA-256' | 'SHA-384' | 'SHA-512';
export async function hash(name: HashName, text: string): Promise<Uint8Array> {
  return new Uint8Array(await crypto.subtle.digest(name, encode(text)));
}

/** One entry per bit: true where the two values differ. */
export function differentBits(a: Uint8Array, b: Uint8Array): boolean[] {
  return Array.from(a).flatMap((byte, i) => Array.from({ length: 8 }, (_, bit) => (((byte ^ (b[i] ?? 0)) >> (7 - bit)) & 1) === 1));
}

// ---- Passwords

/** The first guesses of every attacker. Real lists contain billions of leaked passwords. */
export const commonPasswords = [
  '123456', 'password', '123456789', '12345678', 'qwerty', '111111', '12345', 'abc123', 'password1', 'iloveyou',
  'admin', 'welcome', 'monkey', 'dragon', 'letmein', 'football', 'sunshine', 'master', 'princess', 'shadow',
];

export interface PasswordStrength { alphabet: number; length: number; bits: number; weakness: string | null; }

export function checkPassword(password: string): PasswordStrength {
  const groups: [RegExp, number][] = [[/[a-z]/, 26], [/[A-Z]/, 26], [/[0-9]/, 10], [/[^a-zA-Z0-9]/, 33]];
  const alphabet = groups.filter(([group]) => group.test(password)).reduce((sum, [, size]) => sum + size, 0);
  const length = [...password].length;

  // "P4ssw0rd2024!" is a common word with the changes that attackers try first.
  const plain = password.toLowerCase();
  const word = plain.replace(/[^a-z]+$/, '').replace(/[4@]/g, 'a').replace(/3/g, 'e').replace(/[1!]/g, 'i').replace(/0/g, 'o').replace(/[5$]/g, 's');
  const weakness = commonPasswords.includes(plain) ? 'This is one of the most common passwords. It is among the first guesses.'
    : commonPasswords.includes(word) ? `This is "${word}" with small changes. Attack programs try such changes automatically.`
    : /^(.)\1+$/.test(password) ? 'One character repeated. Attack programs try this early.'
    : null;

  return { alphabet, length, bits: length * Math.log2(Math.max(1, alphabet)), weakness };
}

/** Average time to find a random password: half of all combinations. */
export const secondsToGuess = (bits: number, guessesPerSecond: number) => 2 ** (bits - 1) / guessesPerSecond;

export function formatLongTime(seconds: number): string {
  const units: [number, string][] = [[31_557_600, 'year'], [86_400, 'day'], [3600, 'hour'], [60, 'minute'], [1, 'second']];
  if (seconds < 1) return 'less than a second';
  const years = seconds / units[0][0];
  if (years >= 1e10) return 'longer than the universe exists';
  if (years >= 1e6) return `${Math.round(years / 1e6).toLocaleString('en-US')} million years`;
  const [size, name] = units.find(([unit]) => seconds >= unit)!;
  const count = Math.round(seconds / size);
  return `${count.toLocaleString('en-US')} ${name}${count === 1 ? '' : 's'}`;
}

/** The guess with this number: a, b, ... z, aa, ab, ... */
export function guessAt(index: number, letters: string): string {
  let text = '';
  for (let rest = index + 1; rest > 0; rest = Math.floor((rest - 1) / letters.length)) text = letters[(rest - 1) % letters.length] + text;
  return text;
}

// ---- SQL injection

export interface Account { name: string; password: string; role: string; }
export const accounts: Account[] = [
  { name: 'alice', password: 'sunflower', role: 'customer' },
  { name: 'bob', password: 'tr0ub4dor', role: 'customer' },
  { name: 'admin', password: 'x9!kQ2vL', role: 'administrator' },
];

export const joinedQuery = (name: string, password: string) =>
  `SELECT * FROM users WHERE name = '${name}' AND password = '${password}'`;

type Token = { kind: 'text' | 'word' | 'sign'; value: string };

/** Splits SQL like a database does. Null when a quote is never closed or a sign is unknown. */
function tokenize(sql: string): Token[] | null {
  const tokens: Token[] = [];
  let rest = sql;
  while ((rest = rest.trimStart()) && !rest.startsWith('--')) {
    const match = /^'((?:[^']|'')*)'/.exec(rest) ?? /^(\w+)/.exec(rest) ?? /^(<>|[=()])/.exec(rest);
    if (!match) return null;
    const kind = rest[0] === "'" ? 'text' : /\w/.test(rest[0]) ? 'word' : 'sign';
    tokens.push({ kind, value: match[1].replace(/''/g, "'") });
    rest = rest.slice(match[0].length);
  }
  return tokens;
}

/**
 * Runs the query of the example against the small table. Understands =, <>, AND,
 * OR, NOT, brackets and comments, which is enough to see why joining text is dangerous.
 * @returns The rows, or null for a syntax error.
 */
export function runQuery(sql: string): Account[] | null {
  const where = /WHERE([\s\S]*)$/.exec(sql);
  const tokens = where && tokenize(where[1]);
  if (!tokens) return null;

  try {
    return accounts.filter((row) => {
      let at = 0;
      const next = (word: string) => tokens[at]?.kind !== 'text' && tokens[at]?.value.toUpperCase() === word ? (at++, true) : false;
      const value = (): string => {
        const token = tokens[at++];
        if (token?.kind === 'text' || /^\d+$/.test(token?.value ?? '')) return token.value;
        if (token?.kind === 'word' && Object.hasOwn(row, token.value)) return row[token.value as keyof Account];
        throw new SyntaxError();
      };
      const single = (): boolean => {
        if (next('NOT')) return !single();
        if (next('(')) {
          const inside = or();
          if (!next(')')) throw new SyntaxError();
          return inside;
        }
        const left = value();
        if (next('=')) return left === value();
        if (next('<>')) return left !== value();
        throw new SyntaxError();
      };
      // Both sides are always read, or the position would be wrong.
      const and = (): boolean => {
        let result = single();
        while (next('AND')) result = single() && result;
        return result;
      };
      const or = (): boolean => {
        let result = and();
        while (next('OR')) result = and() || result;
        return result;
      };

      const result = or();
      if (at < tokens.length) throw new SyntaxError();
      return result;
    });
  } catch {
    return null;
  }
}

// ---- Cross-site scripting

/** What a browser would run if this text became part of a page. Nothing runs here: DOMParser only reads. */
export function findScripts(html: string): string[] {
  const page = new DOMParser().parseFromString(html, 'text/html');
  return Array.from(page.querySelectorAll('*')).flatMap((element) => {
    const tag = element.tagName.toLowerCase();
    const found = tag === 'script' ? [`<script> runs: ${element.textContent || element.getAttribute('src') || ''}`] : [];
    for (const { name, value } of Array.from(element.attributes)) {
      if (name.startsWith('on')) found.push(`<${tag}> runs on "${name.slice(2)}": ${value}`);
      else if (/^\s*javascript:/i.test(value)) found.push(`<${tag}> runs after a click: ${value.trim().slice(11)}`);
    }
    return found;
  });
}

// ---- Phishing

export interface UrlCheck { ok: boolean; title: string; text: string; }
export interface UrlReport { before: string; domain: string; after: string; checks: UrlCheck[]; }

const twoPartEndings = new Set(['co', 'com', 'net', 'org', 'ac', 'go', 'gov', 'or', 'in', 'mi', 'edu']);
const shorteners = new Set(['bit.ly', 'tinyurl.com', 't.co', 'goo.gl', 'is.gd', 'cutt.ly', 'rebrand.ly', 'ow.ly']);
const baitWords = /(login|signin|verify|secure|account|update|support|bank|wallet|confirm)/i;

/** The part that somebody has to register and pay for. Nearly right: the full list of endings has thousands of entries. */
export function registeredDomain(host: string): string {
  const parts = host.split('.');
  const count = parts.length > 2 && parts.at(-1)!.length === 2 && twoPartEndings.has(parts.at(-2)!) ? 3 : 2;
  return parts.slice(-count).join('.');
}

export function inspectUrl(text: string): UrlReport | null {
  const address = /^[a-z][a-z0-9+.-]*:/i.test(text.trim()) ? text.trim() : `https://${text.trim()}`;
  let url: URL;
  try {
    url = new URL(address);
  } catch {
    return null;
  }
  if (!/^https?:$/.test(url.protocol) || !url.hostname) return null;

  const host = url.hostname;
  const isIp = /^[\d.]+$/.test(host) || host.startsWith('[');
  const domain = isIp ? host : registeredDomain(host);
  const inside = host.slice(0, host.length - domain.length);
  const login = url.username ? `${url.username}${url.password ? `:${url.password}` : ''}@` : '';

  const checks: UrlCheck[] = [
    { ok: url.protocol === 'https:', title: 'Encrypted', text: url.protocol === 'https:' ? 'Uses https. Phishing sites do that too, so this proves nothing about the owner.' : 'Uses http. Everybody on the way can read and change the page.' },
    { ok: !login, title: 'No text before an @', text: login ? `"${login.slice(0, -1)}" is only a user name. The real site comes after the @.` : 'Nothing is placed in front of the real address.' },
    { ok: !isIp, title: 'Has a name', text: isIp ? 'Only a number. Real companies use their name.' : 'The site has a domain name.' },
    { ok: !host.includes('xn--'), title: 'Normal letters', text: host.includes('xn--') ? 'Contains letters of another alphabet. Some look exactly like Latin letters.' : 'No look-alike letters from other alphabets.' },
    { ok: !/\.[a-z]{2,4}\.|\.[a-z]{2,4}-/i.test(inside), title: 'No second domain inside', text: /\.[a-z]{2,4}\.|\.[a-z]{2,4}-/i.test(inside) ? `"${inside.slice(0, -1)}" looks like a site, but it is only a label chosen by the owner of ${domain}.` : 'The part before the domain does not pretend to be another site.' },
    { ok: !(baitWords.test(domain) && domain.includes('-')), title: 'Plain domain', text: baitWords.test(domain) && domain.includes('-') ? 'Words such as "login" or "verify" joined with a hyphen are typical for phishing.' : 'No typical bait words in the domain.' },
    { ok: !shorteners.has(domain), title: 'Shows its destination', text: shorteners.has(domain) ? 'A short link hides where it leads.' : 'Not a known short-link service.' },
    { ok: !url.port, title: 'Usual port', text: url.port ? `Uses port ${url.port}. Public sites rarely do.` : 'Uses the standard port.' },
  ];

  return { before: `${url.protocol}//${login}${inside}`, domain, after: `${url.port ? `:${url.port}` : ''}${url.pathname}${url.search}${url.hash}`, checks };
}
