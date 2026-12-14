import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter } from "react-router";
import App from "./App.jsx";
import { AppProvider } from "./context/AppContext.jsx";
import { ToastProvider } from "./context/ToastContext.jsx";
import { StartupExperience } from "./components/StartupExperience.jsx";
import "./styles/global.css";

createRoot(document.getElementById("root")).render(
  <StrictMode>
    <BrowserRouter>
      <AppProvider>
        <ToastProvider>
          <StartupExperience>
            <App />
          </StartupExperience>
        </ToastProvider>
      </AppProvider>
    </BrowserRouter>
  </StrictMode>,
);
