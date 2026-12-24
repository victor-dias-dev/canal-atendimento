export type Citation = { id: string; title: string; score: number };

export type Proposal = {
  id: string;
  kind: string;
  amountCents: number;
  status: string;
  draft: {
    summary?: string;
    pixKey?: string;
    recipientName?: string;
    feeCents?: number;
    last4?: string;
    source?: string;
    count?: number;
    institution?: string;
    consent?: string;
    checklist?: string[];
  };
};

export type Turn = {
  reply: string;
  intent: string;
  confidence: number;
  citations: Citation[];
  proposal: Proposal | null;
};

export type ChatItem = {
  role: "user" | "assistant";
  text: string;
  turn?: Turn;
};
