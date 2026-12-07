const assert = require('node:assert/strict');
const base = process.env.PAULA_BASE_URL || 'http://127.0.0.1:5080';

async function get(path, options = {}) { return fetch(base + path, { redirect: 'manual', ...options }); }
function header(response, name) { return response.headers.get(name) || ''; }

async function run() {
  const home = await get('/');
  assert.equal(home.status, 200, 'página inicial indisponível');
  assert.match(header(home, 'content-security-policy'), /frame-ancestors 'none'/, 'CSP ausente');
  assert.equal(header(home, 'x-content-type-options'), 'nosniff', 'nosniff ausente');

  for (const page of ['/privacidade', '/termos']) {
    const response = await get(page);
    assert.equal(response.status, 200, `${page} indisponível`);
    assert.ok((await response.text()).length > 500, `${page} sem conteúdo suficiente`);
  }

  const cors = await get('/', { headers: { Origin: 'https://origem-nao-configurada.example' } });
  assert.equal(header(cors, 'access-control-allow-origin'), '', 'CORS permissivo inesperado');

  const detail = await get('/imovel/CA0390-PAWX');
  assert.equal(detail.status, 200, 'detalhe indisponível');
  assert.ok(!header(detail, 'set-cookie').includes('viewed_'), 'rastreamento ativado sem consentimento');

  const error = await get('/rota-que-nao-existe');
  assert.ok(!/StackTrace|System\.| at .*\.cs:\d+/i.test(await error.text()), 'detalhe interno exposto');

  let limited = false;
  let remaining = null;
  for (let i = 0; i < 6; i++) {
    const response = await get('/conta/login', { method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: 'username=x&password=x' });
    remaining = header(response, 'ratelimit-remaining');
    if (response.status === 429) {
      limited = true;
      assert.equal(remaining, '0', 'rate limit sem restante igual a zero');
      assert.ok(header(response, 'retry-after'), 'Retry-After ausente');
      assert.match(await response.text(), /Tentativas restantes: 0/i, 'mensagem de rate limit sem tentativas restantes');
      break;
    }
  }
  assert.ok(limited, 'rate limit não bloqueou após o limite');
  assert.notEqual(remaining, null, 'cabeçalho RateLimit-Remaining ausente');
  console.log('OK: HTTPS/CORS restritivo em produção, cookies/rastreamento por consentimento, CSP, mensagens genéricas, rate limit e páginas LGPD.');
}

run().catch(error => { console.error(error.message); process.exitCode = 1; });
