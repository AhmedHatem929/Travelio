import { Navigate, useLocation } from "react-router";
import { useApp } from "../context/AppContext.jsx";
import { hasAnyRole } from "../services/repositories/authRepository.js";

export function RoleGuard({ allowedRoles = [], children }) {
  const { user, authReady } = useApp();
  const location = useLocation();

  if (!authReady) {
    return null;
  }

  if (!user) {
    return <Navigate to="/sign-in" replace state={{ from: `${location.pathname}${location.search}` }} />;
  }

  if (allowedRoles.length && !hasAnyRole(user, allowedRoles)) {
    return <Navigate to="/" replace />;
  }

  return children;
}
