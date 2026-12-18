import { realpath, readFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { extname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = await realpath(fileURLToPath(new URL('.', import.meta.url)));
const portArg = process.argv[2] ?? '4173';
const port = Number(portArg);
if (!/^\d+$/.test(portArg) || port < 1 || port > 65535) {
  console.error('Informe uma porta entre 1 e 65535. Exemplo: node serve.mjs 4173');
  process.exit(1);
}

const types = new Map([
  ['.js', 'text/javascript; charset=utf-8'],
  ['.css', 'text/css; charset=utf-8'],
  ['.svg', 'image/svg+xml'],
  ['.woff2', 'font/woff2'],
]);

const server = createServer(async (req, res) => {
  res.setHeader('Cache-Control', 'no-store');
  res.setHeader('X-Content-Type-Options', 'nosniff');
  if (req.method !== 'GET' && req.method !== 'HEAD') {
    return res.writeHead(405, { Allow: 'GET, HEAD' }).end();
  }

  let path;
  try {
    path = decodeURIComponent(req.url.split('?')[0]);
  } catch {
    return res.writeHead(400).end();
  }

  const name = path === '/' ? 'index.html' : path.slice(1);
  const parts = name.split('/');
  const type = name === 'index.html' ? 'text/html; charset=utf-8' : types.get(extname(name));
  if (!path.startsWith('/') || !type ||
      (parts.length > 1 && parts[0] !== 'assets') ||
      parts.some(part => !/^[a-zA-Z0-9_-][a-zA-Z0-9_.-]*$/.test(part))) {
    return res.writeHead(404).end();
  }

  try {
    const file = resolve(root, name);
    // Impede que links simbólicos exponham arquivos fora da lista permitida.
    if (await realpath(file) !== file) return res.writeHead(404).end();
    const data = await readFile(file);
    res.writeHead(200, { 'Content-Type': type, 'Content-Length': data.length });
    res.end(req.method === 'HEAD' ? undefined : data);
  } catch {
    res.writeHead(404).end();
  }
});

server.on('error', error => {
  console.error(`Falha ao iniciar o servidor na porta ${port} (${error.code}).`);
  process.exitCode = 1;
});
server.listen(port, '127.0.0.1', () => {
  console.log(`POC disponível em http://127.0.0.1:${port}/`);
});
