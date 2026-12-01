import TryOn from "./TryOn.jsx";
import "./styles.css";

export default function App() {
  return (
    <>
      <header><span className="brand">Nile Fashion</span></header>
      <main>
        <h1>Try it on, live.</h1>
        <p className="lead">See how a piece sits on you through your camera, and get a size suggestion before you order.</p>
        <TryOn />
      </main>
    </>
  );
}
