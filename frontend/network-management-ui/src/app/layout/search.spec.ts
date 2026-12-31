import { parseSearch } from './search';

describe('parseSearch', () => {
  it.each([
    ['443', { port: 443 }],
    [' 10.0.0.5 ', { ip: '10.0.0.5' }],
    ['fe80::1', { ip: 'fe80::1' }],
    ['70000', null], ['256.1.1.1', null], ['10.0.0', null], ['router', null], ['', null], [':', null],
  ])('reads "%s"', (text, expected) => expect(parseSearch(text)).toEqual(expected));
});
