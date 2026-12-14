import { Route, Routes } from "react-router";
import { Layout } from "./components/Layout.jsx";
import { RoleGuard } from "./components/RoleGuard.jsx";

// Auth
import CreateAccount from "./pages/auth/CreateAccount.jsx";
import SignIn from "./pages/auth/SignIn.jsx";
import VerifyEmail from "./pages/auth/VerifyEmail.jsx";

// Traveler
import AttractionDetail from "./pages/traveler/AttractionDetail.jsx";
import Attractions from "./pages/traveler/Attractions.jsx";
import DestinationDetail from "./pages/traveler/DestinationDetail.jsx";
import Destinations from "./pages/traveler/Destinations.jsx";
import Favorites from "./pages/traveler/Favorites.jsx";
import GuideDetail from "./pages/traveler/GuideDetail.jsx";
import Guides from "./pages/traveler/Guides.jsx";
import Home from "./pages/traveler/Home.jsx";
import Itinerary from "./pages/traveler/Itinerary.jsx";
import PlaceDetail from "./pages/traveler/PlaceDetail.jsx";
import Places from "./pages/traveler/Places.jsx";
import Plan from "./pages/traveler/Plan.jsx";
import SavedTrips from "./pages/traveler/SavedTrips.jsx";
import TravelGuide from "./pages/traveler/TravelGuide.jsx";

// Guides (Providers)
import GuideApplication from "./pages/guides/GuideApplication.jsx";
import GuidePortal from "./pages/guides/GuidePortal.jsx";
import ProviderLanding from "./pages/providers/ProviderLanding.jsx";

// Admin
import Admin from "./pages/admin/Admin.jsx";

// General
import About from "./pages/general/About.jsx";
import Contact from "./pages/general/Contact.jsx";
import NotFound from "./pages/general/NotFound.jsx";
import Settings from "./pages/general/Settings.jsx";
import TrustAndSafety from "./pages/general/TrustAndSafety.jsx";

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route path="/" element={<Home />} />
        <Route path="/destinations" element={<Destinations />} />
        <Route path="/destinations/:slug" element={<DestinationDetail />} />
        <Route path="/attractions" element={<Attractions />} />
        <Route path="/attractions/:slug" element={<AttractionDetail />} />
        <Route path="/guides" element={<Guides />} />
        <Route path="/guides/:slug" element={<GuideDetail />} />
        <Route path="/places" element={<Places />} />
        <Route path="/places/:kind/:slug" element={<PlaceDetail />} />
        <Route path="/places/:slug" element={<PlaceDetail />} />
        <Route path="/travel-guide" element={<TravelGuide />} />
        <Route path="/trust-and-safety" element={<TrustAndSafety />} />
        <Route path="/plan" element={<Plan />} />
        <Route path="/itinerary" element={<Itinerary />} />
        <Route path="/itinerary/:id" element={<Itinerary />} />
        <Route path="/itineraries/shared/:shareCode" element={<Itinerary />} />
        <Route
          path="/saved-trips"
          element={
            <RoleGuard allowedRoles={["Traveler", "Provider", "Editor", "Moderator", "Admin"]}>
              <SavedTrips />
            </RoleGuard>
          }
        />
        <Route
          path="/favorites"
          element={
            <RoleGuard allowedRoles={["Traveler", "Provider", "Editor", "Moderator", "Admin"]}>
              <Favorites />
            </RoleGuard>
          }
        />
        <Route path="/sign-in" element={<SignIn />} />
        <Route path="/create-account" element={<CreateAccount />} />
        <Route path="/verify-email" element={<VerifyEmail />} />
        <Route path="/become-a-provider" element={<ProviderLanding />} />
        <Route
          path="/guide-portal"
          element={
            <RoleGuard allowedRoles={["Traveler", "Provider", "Admin"]}>
              <GuidePortal />
            </RoleGuard>
          }
        />
        <Route
          path="/guide-application"
          element={
            <RoleGuard allowedRoles={["Traveler", "Provider", "Admin"]}>
              <GuideApplication />
            </RoleGuard>
          }
        />
        <Route
          path="/admin"
          element={
            <RoleGuard allowedRoles={["Editor", "Moderator", "Admin"]}>
              <Admin />
            </RoleGuard>
          }
        />
        <Route
          path="/settings"
          element={
            <RoleGuard allowedRoles={["Traveler", "Provider", "Editor", "Moderator", "Admin"]}>
              <Settings />
            </RoleGuard>
          }
        />
        <Route path="/about" element={<About />} />
        <Route path="/contact" element={<Contact />} />
        <Route path="/not-found" element={<NotFound />} />
        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  );
}
