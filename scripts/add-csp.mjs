// Escreve a Content-Security-Policy no _headers do site publicado (Cloudflare Pages).
//
//   node scripts/add-csp.mjs <pasta wwwroot publicada> <endereço da Api>
//
// Por que um script, e não a CSP fixa no _headers do repositório:
// o index.html tem scripts INLINE (tema antes do Blazor, acordar a Api e o importmap que o
// .NET gera no publish, com os nomes dos arquivos com hash). Sem 'unsafe-inline', cada um só
// roda se o hash SHA-256 do conteúdo dele estiver na política. O importmap muda a cada build,
// então o hash é calculado aqui, no deploy, a partir do index.html que vai para o ar.
import { createHash } from "node:crypto";
import { readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";

const [wwwroot, apiBaseUrl] = process.argv.slice(2);
if (!wwwroot || !apiBaseUrl) {
    console.error("Uso: node scripts/add-csp.mjs <wwwroot> <ApiBaseUrl>");
    process.exit(1);
}

const html = readFileSync(join(wwwroot, "index.html"), "utf8");

// Só os <script> SEM src: os com src são liberados por 'self'.
// O navegador calcula o hash depois de trocar CRLF por LF (o parser do HTML faz isso),
// então o mesmo vale aqui: o index.html pode ter vindo de um checkout no Windows.
const hashes = [...html.matchAll(/<script(?![^>]*\ssrc=)[^>]*>([\s\S]*?)<\/script>/g)]
    .map(([, body]) => body.replace(/\r\n?/g, "\n"))
    .map(body => `'sha256-${createHash("sha256").update(body, "utf8").digest("base64")}'`);

if (hashes.length === 0) {
    console.error("Nenhum script inline encontrado no index.html: o formato mudou?");
    process.exit(1);
}

const api = new URL(apiBaseUrl).origin;

const policy = [
    "default-src 'self'",
    // 'wasm-unsafe-eval': o .NET compila o .wasm no navegador. NÃO libera eval() de JavaScript.
    `script-src 'self' 'wasm-unsafe-eval' ${hashes.join(" ")}`,
    // 'unsafe-inline' em estilo: o Blazor e o MudBlazor usam style="..." e <style> gerados.
    // Estilo injetado não executa código; o que protege os tokens é o script-src acima.
    "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com",
    "font-src 'self' https://fonts.gstatic.com",
    "img-src 'self' data:",
    `connect-src 'self' ${api}`,
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
].join("; ");

// Entra no bloco "/*" do _headers que já está no repositório (nosniff, X-Frame-Options...)
const headersPath = join(wwwroot, "_headers");
const headers = readFileSync(headersPath, "utf8").replace(/\r\n/g, "\n");
const marker = "/*\n";
if (!headers.includes(marker)) {
    console.error("O _headers não tem o bloco /*");
    process.exit(1);
}
writeFileSync(headersPath, headers.replace(marker, `${marker}  Content-Security-Policy: ${policy}\n`));

console.log(`CSP escrita com ${hashes.length} hash(es) de script inline; Api: ${api}`);
