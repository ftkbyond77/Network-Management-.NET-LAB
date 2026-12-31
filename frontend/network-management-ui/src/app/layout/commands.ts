export type Command =
  | { name: 'help' | 'status' | 'adapters' | 'stop' | 'clear' }
  | { name: 'start'; adapter: number | null; filter: string | null }
  | { name: 'filter'; filter: string | null }
  | { name: 'packets'; count: number }
  | { name: 'use'; collector: number }
  | { name: 'error'; message: string };

export const help = [
  ['start [adapter] [filter]', 'Start capture. Example: start 1 tcp port 443'],
  ['stop', 'Stop capture'],
  ['filter <filter | off>', 'Change the capture filter. Example: filter udp port 53'],
  ['adapters', 'List the network adapters with their numbers'],
  ['status', 'Show the collectors and what they do'],
  ['use <number>', 'Choose a collector, when there are several'],
  ['packets [count]', 'Show the last packets that were captured'],
  ['clear', 'Empty this console'],
] as const;

const wholeNumber = (text: string | undefined) => text && /^\d{1,4}$/.test(text) ? Number(text) : null;

/** Knows only these commands. Nothing that is typed here reaches a shell. */
export function parseCommand(line: string): Command {
  const [word = '', ...rest] = line.trim().split(/\s+/);
  const name = word.toLowerCase();

  switch (name) {
    case 'help': case 'status': case 'adapters': case 'stop': case 'clear':
      return rest.length ? { name: 'error', message: `"${name}" takes nothing after it.` } : { name };
    case 'start': {
      const adapter = wholeNumber(rest[0]);
      return { name, adapter, filter: rest.slice(adapter === null ? 0 : 1).join(' ') || null };
    }
    case 'filter':
      if (!rest.length) return { name: 'error', message: 'Type a filter, or "filter off".' };
      return { name, filter: rest.length === 1 && rest[0].toLowerCase() === 'off' ? null : rest.join(' ') };
    case 'packets': {
      const count = rest.length ? wholeNumber(rest[0]) : 10;
      return count && count <= 100 ? { name, count } : { name: 'error', message: 'Type a number from 1 to 100.' };
    }
    case 'use': {
      const collector = wholeNumber(rest[0]);
      return collector ? { name, collector } : { name: 'error', message: 'Type the number of a collector. "status" lists them.' };
    }
    default:
      return { name: 'error', message: `Unknown command "${word}". Type "help" to see all commands.` };
  }
}
