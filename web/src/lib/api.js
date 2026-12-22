async function request(method, path, body, headers = {}) {
  const res = await fetch(path, {
    method,
    headers: { "Content-Type": "application/json", ...headers },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await res.text();
  let data = null;
  if (text) { try { data = JSON.parse(text); } catch { data = { title: text }; } }
  if (!res.ok) {
    const err = new Error(data?.title || `HTTP ${res.status}`);
    err.status = res.status;
    err.data = data;
    throw err;
  }
  return data;
}

export const api = {
  get: (path, headers) => request("GET", path, undefined, headers),
  post: (path, body, headers) => request("POST", path, body ?? {}, headers),
  put: (path, body, headers) => request("PUT", path, body ?? {}, headers),
  del: (path, headers) => request("DELETE", path, undefined, headers),
};
