import {
  accounts, checkPassword, differentBits, findScripts, formatLongTime, guessAt, hash, inspectUrl, joinedQuery, runQuery, toHex,
} from './tools';

const names = (sql: string) => runQuery(sql)?.map((row) => row.name);

describe('simulation', () => {
  it('calculates real hashes', async () => {
    expect(toHex(await hash('SHA-256', 'abc'))).toBe('ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad');
  });

  it('finds the bits that differ', () => {
    expect(differentBits(new Uint8Array([0b10000001]), new Uint8Array([0b00000001]))).toEqual([true, ...Array(7).fill(false)]);
  });

  it('recognises common passwords, also in disguise', () => {
    expect(checkPassword('password').weakness).toContain('most common');
    expect(checkPassword('P4ssw0rd2024!').weakness).toContain('"password"');
    expect(checkPassword('vK8#qLm2zR').weakness).toBeNull();
    expect(checkPassword('aB1!').alphabet).toBe(95);
  });

  it('counts guesses without leaving any out', () => {
    expect([0, 25, 26, 701, 702].map((i) => guessAt(i, 'abcdefghijklmnopqrstuvwxyz'))).toEqual(['a', 'z', 'aa', 'zz', 'aaa']);
  });

  it('writes long times in words', () => {
    expect(formatLongTime(0.1)).toBe('less than a second');
    expect(formatLongTime(60)).toBe('1 minute');
    expect(formatLongTime(7200)).toBe('2 hours');
    expect(formatLongTime(1e30)).toBe('longer than the universe exists');
  });

  it('runs the example query like a database', () => {
    expect(names(joinedQuery('alice', 'sunflower'))).toEqual(['alice']);
    expect(names(joinedQuery('alice', 'wrong'))).toEqual([]);
    expect(names(joinedQuery("admin' --", ''))).toEqual(['admin']);
    expect(names(joinedQuery('x', "' OR '1'='1"))).toHaveLength(accounts.length);
    expect(names(joinedQuery("O'Brien", 'x'))).toBeUndefined();
    expect(names(joinedQuery("O''Brien", 'x'))).toEqual([]);
  });

  it('finds code in text without running it', () => {
    expect(findScripts('<b>Hello</b>')).toEqual([]);
    expect(findScripts('<script>steal()</script><img src=x onerror="steal()"><a href="javascript:steal()">x</a>')).toHaveLength(3);
  });

  it('finds the real domain of an address', () => {
    expect(inspectUrl('https://www.bank.co.th/login')?.domain).toBe('bank.co.th');
    expect(inspectUrl('https://www.bank.co.th/login')?.checks.every((c) => c.ok)).toBe(true);
    expect(inspectUrl('https://paypal.com.account-verify.example/')?.domain).toBe('account-verify.example');
    expect(inspectUrl('https://google.com@evil.example/')?.domain).toBe('evil.example');
    expect(inspectUrl('http://192.0.2.7/')?.checks.filter((c) => !c.ok)).toHaveLength(2);
    expect(inspectUrl('javascript:alert(1)')).toBeNull();
  });
});
