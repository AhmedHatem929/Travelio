#!/bin/sh

if ! printf '%s' "${TRAVELIO_API_UPSTREAM:-}" |
  grep -Eq '^https?://[A-Za-z0-9][A-Za-z0-9.-]*(:[0-9]{1,5})?$'; then
  echo "TRAVELIO_API_UPSTREAM must be set to the API origin, e.g. http://travelio-api:8080." >&2
  exit 1
fi
