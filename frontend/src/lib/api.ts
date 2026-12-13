const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5080";

export type HealthResponse = {
  status: string;
  service: string;
  environment: string;
  aiMode: string;
  timestampUtc: string;
};

export async function getHealth(signal?: AbortSignal): Promise<HealthResponse> {
  const response = await fetch(`${API_BASE_URL}/api/health`, {
    signal,
    cache: "no-store",
    headers: { Accept: "application/json" },
  });

  if (!response.ok) {
    throw new Error(`API responded with HTTP ${response.status}`);
  }

  return (await response.json()) as HealthResponse;
}
