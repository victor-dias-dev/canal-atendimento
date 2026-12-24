import { FormEvent, useState } from "react";
import { formatCents } from "./money";
import type { ChatItem, Proposal, Turn } from "./types";

const examples = [
  "qual o limite do pix",
  "pix de 150 para maria@email.com",
  "lote de boletos pela planilha",
  "transferir via open finance 200 reais",
  "bloquear cartão final 4321",
];

async function requestJson<T>(url: string, init: RequestInit): Promise<T> {
  const response = await fetch(url, { ...init, signal: AbortSignal.timeout(15_000) });
  const body = (await response.json().catch(() => ({}))) as { error?: string };
  if (!response.ok) {
    throw new Error(body.error ?? `A requisição falhou (${response.status}).`);
  }
  return body as T;
}

export function App() {
  const [token, setToken] = useState<string | null>(null);
  const [username, setUsername] = useState("maria");
  const [loginPassword, setLoginPassword] = useState("demo");
  const [role, setRole] = useState("");
  const [items, setItems] = useState<ChatItem[]>([]);
  const [draft, setDraft] = useState("");
  const [password, setPassword] = useState("");
  const [pending, setPending] = useState<Proposal | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);

  async function login(event: FormEvent) {
    event.preventDefault();
    setError("");
    setBusy(true);
    try {
      const body = await requestJson<{ accessToken: string; user: { role: string } }>("/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ username, password: loginPassword }),
      });
      setToken(body.accessToken);
      setRole(body.user.role);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : "Login recusado.");
    } finally {
      setBusy(false);
    }
  }

  async function send(event: FormEvent) {
    event.preventDefault();
    if (!token || !draft.trim() || busy) return;
    const message = draft.trim();
    setDraft("");
    setError("");
    setBusy(true);
    setItems((current) => [...current, { role: "user", text: message }]);
    try {
      const turn = await requestJson<Turn>("/api/chat", {
        method: "POST",
        headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
        body: JSON.stringify({ message }),
      });
      setItems((current) => [...current, { role: "assistant", text: turn.reply, turn }]);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : "Não foi possível enviar a mensagem.");
    } finally {
      setBusy(false);
    }
  }

  async function authorize(event: FormEvent) {
    event.preventDefault();
    if (!token || !pending || busy) return;
    setError("");
    setBusy(true);
    try {
      const body = await requestJson<{
        executed: boolean;
        balanceCents: number;
        proposal?: { reason?: string };
      }>(`/api/proposals/${pending.id}/authorize`, {
        method: "POST",
        headers: { "Content-Type": "application/json", Authorization: `Bearer ${token}` },
        body: JSON.stringify({ transactionalPassword: password }),
      });
      const text = body.executed
        ? `Operação executada no core. Novo saldo ${formatCents(body.balanceCents)}.`
        : body.proposal?.reason ?? "Proposta enviada para aprovação.";
      setItems((current) => [...current, { role: "assistant", text }]);
      setPassword("");
      setPending(null);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : "Não foi possível autorizar a proposta.");
    } finally {
      setBusy(false);
    }
  }

  if (!token) {
    return (
      <main className="login">
        <form onSubmit={login}>
          <h1>Canal empresas</h1>
          <p>Protótipo de estudo. Entre como maria (gestora) ou joao (operador). Senha de login: demo.</p>
          <input
            value={username}
            autoComplete="username"
            aria-label="Usuário"
            onChange={(event) => setUsername(event.target.value)}
          />
          <input
            type="password"
            value={loginPassword}
            autoComplete="current-password"
            aria-label="Senha"
            onChange={(event) => setLoginPassword(event.target.value)}
          />
          <button type="submit" disabled={busy}>
            {busy ? "Entrando..." : "Entrar"}
          </button>
          {error && <p className="error">{error}</p>}
        </form>
      </main>
    );
  }

  return (
    <main className="app">
      <header>
        <strong>Assistente da conta empresa</strong>
        <span>alçada: {role}</span>
      </header>
      <section className="thread">
        {items.map((item, index) => (
          <article key={index} className={item.role}>
            <p>{item.text}</p>
            {item.turn?.citations?.length ? (
              <ul>
                {item.turn.citations.map((citation) => (
                  <li key={citation.id}>
                    {citation.title} · {citation.score}
                  </li>
                ))}
              </ul>
            ) : null}
            {item.turn?.proposal ? (
              <button type="button" onClick={() => setPending(item.turn!.proposal)}>
                Abrir proposta: {item.turn.proposal.draft.summary ?? item.turn.proposal.kind} ·{" "}
                {formatCents(item.turn.proposal.amountCents)}
              </button>
            ) : null}
          </article>
        ))}
      </section>
      <div className="examples">
        {examples.map((example) => (
          <button key={example} type="button" onClick={() => setDraft(example)}>
            {example}
          </button>
        ))}
      </div>
      <form className="composer" onSubmit={send}>
        <input
          value={draft}
          maxLength={4000}
          onChange={(event) => setDraft(event.target.value)}
          placeholder="Escreva para o assistente"
        />
        <button type="submit" disabled={busy}>
          {busy ? "Enviando..." : "Enviar"}
        </button>
      </form>
      {error && <p className="error">{error}</p>}
      {pending && (
        <form className="dialog" onSubmit={authorize}>
          <h2>Autorizar no core</h2>
          <p>{pending.draft.summary}</p>
          <p>Senha transacional de demonstração: 2580</p>
          <input
            type="password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            placeholder="Senha transacional"
          />
          <button type="submit" disabled={busy}>
            {busy ? "Confirmando..." : "Confirmar"}
          </button>
          <button type="button" disabled={busy} onClick={() => setPending(null)}>
            Fechar
          </button>
        </form>
      )}
    </main>
  );
}
