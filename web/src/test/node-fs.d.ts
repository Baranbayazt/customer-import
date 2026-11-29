// The web app has no Node types; one test reads .env.example from disk to keep the demo note in step.
declare module 'node:fs' {
  export function readFileSync(path: string, encoding: 'utf8'): string;
}
