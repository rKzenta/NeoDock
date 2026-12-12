import { Features } from "./sections/Features";
import { Footer } from "./sections/Footer";
import { Hero } from "./sections/Hero";
import { Install } from "./sections/Install";
import { Screenshots } from "./sections/Screenshots";

export default function App() {
  return (
    <>
      <main className="overflow-x-clip">
        <Hero />
        <Features />
        <Screenshots />
        <Install />
      </main>
      <Footer />
    </>
  );
}
