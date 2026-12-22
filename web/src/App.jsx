import { lazy, Suspense } from "react";
import { usePath } from "./lib/router.jsx";
import Landing from "./Landing.jsx";
import { StoreProvider } from "./store/StoreContext.jsx";
import { Drawer, Footer, Header } from "./store/Layout.jsx";
import Home from "./store/Home.jsx";
import Product from "./store/Product.jsx";
import Legal from "./store/Legal.jsx";
import { Checkout, Confirmed } from "./store/Checkout.jsx";
import "./styles.css";

const TryOn = lazy(() => import("./TryOn.jsx"));
const Admin = lazy(() => import("./admin/Admin.jsx"));

// Plain localhost is the demo hub; any other host (a store subdomain or a merchant's own domain) is a storefront.
const isHub = ["localhost", "127.0.0.1"].includes(location.hostname);

function StoreApp({ path }) {
  const route = path.split("?")[0];
  let page = <Home />;
  if (route.startsWith("/p/")) page = <Product slug={decodeURIComponent(route.slice(3))} />;
  else if (route === "/checkout") page = <Checkout />;
  else if (route === "/privacy") page = <Legal kind="privacy" />;
  else if (route === "/terms") page = <Legal kind="terms" />;
  else if (route.startsWith("/order/")) page = <Confirmed number={route.slice(7)} />;
  return (
    <>
      <Header />
      <main>{page}</main>
      <Footer />
      <Drawer />
    </>
  );
}

export default function App() {
  const path = usePath();
  if (isHub) {
    if (path.startsWith("/admin")) return <Suspense fallback={<div className="center muted">...</div>}><Admin /></Suspense>;
    if (path.startsWith("/lab")) return (
      <main className="wrap"><h1>Try-on lab</h1><Suspense fallback="..."><TryOn /></Suspense></main>
    );
    return <Landing />;
  }
  return <StoreProvider><StoreApp path={path} /></StoreProvider>;
}
