import { useEffect, useState } from "react";

// A tiny history-API router: enough for a storefront, with no extra dependency.
export function navigate(to) {
  history.pushState({}, "", to);
  window.dispatchEvent(new Event("nav"));
  window.scrollTo(0, 0);
}

export function usePath() {
  const read = () => location.pathname + location.search;
  const [path, setPath] = useState(read);
  useEffect(() => {
    const f = () => setPath(read());
    addEventListener("nav", f);
    addEventListener("popstate", f);
    return () => { removeEventListener("nav", f); removeEventListener("popstate", f); };
  }, []);
  return path;
}

export function Link({ to, children, ...rest }) {
  const onClick = (e) => {
    if (e.metaKey || e.ctrlKey || e.shiftKey || e.button !== 0) return;
    e.preventDefault();
    navigate(to);
  };
  return <a href={to} onClick={onClick} {...rest}>{children}</a>;
}
