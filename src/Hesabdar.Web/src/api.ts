export type Table = { id: number; schema: string; name: string; rows: number };
export type Backup = {
  file: string;
  remembered: boolean;
  server: string;
  tables: Table[];
  header: { database: string; date: string; version: string };
  profile: { company?: string; year?: string };
};
export type Preview = { columns: string[]; rows: (string | null)[][] };
export const fa = (s: string) => s.replaceAll("ي", "ی").replaceAll("ك", "ک");
export const number = (n: number) => n.toLocaleString("fa-IR");

export class ApiError extends Error {
  constructor(
    message: string,
    readonly details?: string,
  ) {
    super(message);
  }
}

export async function api<T>(path: string, body?: object): Promise<T> {
  const response = await fetch(
    "/api/" + path,
    body
      ? {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify(body),
        }
      : undefined,
  );
  const data = await response.json();
  if (!response.ok) throw new ApiError(data.error, data.details ?? data.code);
  return data;
}

declare global {
  interface Window {
    chrome?: {
      webview?: {
        addEventListener(
          type: "message",
          cb: (e: MessageEvent<string>) => void,
        ): void;
        removeEventListener(
          type: "message",
          cb: (e: MessageEvent<string>) => void,
        ): void;
        postMessageWithAdditionalObjects(msg: string, files: File[]): void;
      };
    };
  }
}
