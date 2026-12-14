import { useCallback, useEffect, useState } from "react";
import { Link, useNavigate } from "react-router";
import { Badge, EmptyState, ErrorBanner, LoadingState } from "../../components/ui.jsx";
import { useApp } from "../../context/AppContext.jsx";
import { useToast } from "../../context/ToastContext.jsx";
import { useI18n } from "../../i18n/index.js";
import { guidesRepository, planningRepository } from "../../services/repositories/index.js";
import { formatDate, regionLabel } from "../../utils/format.js";

export default function SavedTrips() {
  const { setItinerary, setActiveItineraryId, hasRole } = useApp();
  const { push } = useToast();
  const { language, t } = useI18n();
  const navigate = useNavigate();

  const [trips, setTrips] = useState([]);
  const [inquiries, setInquiries] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [renameId, setRenameId] = useState(null);
  const [titleInput, setTitleInput] = useState("");
  const [busyId, setBusyId] = useState(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const [tripsRes, inqRes] = await Promise.all([
        planningRepository.listMyItineraries(1, 30),
        hasRole("Traveler", "Admin")
          ? guidesRepository.fetchSentInquiries(1, 20).catch(() => ({ items: [] }))
          : Promise.resolve({ items: [] }),
      ]);
      setTrips(tripsRes?.items || []);
      setInquiries(inqRes?.items || []);
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [hasRole]);

  useEffect(() => {
    load();
  }, [load]);

  if (loading) return <LoadingState />;

  const handleRename = async (tripId) => {
    if (!titleInput.trim()) return;
    setBusyId(tripId);
    try {
      const updated = await planningRepository.renameItinerary(tripId, titleInput.trim());
      setTrips((prev) => prev.map((x) => (x.id === tripId ? updated : x)));
      setRenameId(null);
      push(t("savedTrips.toastRenamed"));
    } catch (err) {
      push(err?.message || "Could not rename trip.", "warn");
    } finally {
      setBusyId(null);
    }
  };

  const handleDelete = async (tripId) => {
    setBusyId(tripId);
    try {
      await planningRepository.deleteItinerary(tripId);
      setTrips((prev) => prev.filter((x) => x.id !== tripId));
      push(t("savedTrips.toastDeleted"));
    } catch (err) {
      push(err?.message || "Could not delete trip.", "warn");
    } finally {
      setBusyId(null);
    }
  };

  return (
    <div className="wrap" style={{ paddingBottom: 72 }}>
      <h1 style={{ marginTop: 28 }}>{t("savedTrips.title")}</h1>
      <ErrorBanner error={error} onRetry={load} />

      {!trips.length ? (
        <EmptyState
          title={t("savedTrips.emptyTitle")}
          text={t("savedTrips.emptyText")}
          action={
            <Link className="btn btn-primary" to="/plan">
              {t("savedTrips.emptyAction")}
            </Link>
          }
        />
      ) : (
        <div className="saved-list">
          {trips.map((trip) => (
            <article key={trip.id} className="saved-item">
              <div>
                {renameId === trip.id ? (
                  <form
                    onSubmit={(e) => {
                      e.preventDefault();
                      handleRename(trip.id);
                    }}
                    className="cta-row"
                  >
                    <input value={titleInput} onChange={(e) => setTitleInput(e.target.value)} />
                    <button type="submit" className="btn btn-primary" disabled={busyId === trip.id}>
                      {t("common.save")}
                    </button>
                    <button type="button" className="btn btn-ghost" onClick={() => setRenameId(null)}>
                      {t("common.close")}
                    </button>
                  </form>
                ) : (
                  <h2>{trip.title}</h2>
                )}
                <p className="small muted">
                  {regionLabel(trip.regionCode, language)} ·{" "}
                  {t("savedTrips.daysSummary", {
                    count: trip.durationDays || 0,
                    date: formatDate(trip.updatedAt, language),
                  })}
                </p>
              </div>
              <div className="cta-row">
                <button
                  type="button"
                  className="btn btn-primary"
                  onClick={() => {
                    setItinerary(trip);
                    setActiveItineraryId(trip.id);
                    push(t("savedTrips.toastOpened"));
                    navigate(`/itinerary/${trip.id}`);
                  }}
                >
                  {t("common.edit")}
                </button>
                <button
                  type="button"
                  className="btn btn-ghost"
                  onClick={() => {
                    setRenameId(trip.id);
                    setTitleInput(trip.title);
                  }}
                >
                  {t("common.rename")}
                </button>
                <button
                  type="button"
                  className="btn btn-ghost"
                  disabled={busyId === trip.id}
                  onClick={() => handleDelete(trip.id)}
                >
                  {t("common.delete")}
                </button>
              </div>
            </article>
          ))}
        </div>
      )}

      {inquiries.length > 0 ? (
        <section style={{ marginTop: 48 }}>
          <h2>Sent Guide Inquiries</h2>
          <table className="table">
            <thead>
              <tr>
                <th>Guide</th>
                <th>Dates</th>
                <th>Status</th>
                <th>Sent</th>
              </tr>
            </thead>
            <tbody>
              {inquiries.map((inq) => (
                <tr key={inq.id}>
                  <td>
                    <Link to={`/guides/${inq.providerId}`}>{inq.providerName}</Link>
                    <div className="small muted">{inq.message}</div>
                    {inq.providerResponseNotes ? (
                      <div className="small">Reply: {inq.providerResponseNotes}</div>
                    ) : null}
                    <div className="small muted">Inquiry ID: {inq.id}</div>
                  </td>
                  <td>{inq.preferredDates}</td>
                  <td>
                    <Badge>{inq.status}</Badge>
                  </td>
                  <td>{formatDate(inq.createdAt, language)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      ) : null}
    </div>
  );
}
