import type { CheckInLocation } from "../../api/checkIns";

/** Parte do `navigator.geolocation` usada pela coleta. Tipo próprio para o teste trocar por um dublê. */
export type GeolocationLike = Pick<Geolocation, "getCurrentPosition">;

/** Leitura da posição: baixa precisão, cache de 1 minuto e 3 s no máximo (a portaria não espera). */
const LOCATION_OPTIONS: PositionOptions = { enableHighAccuracy: false, timeout: 3000, maximumAge: 60000 };
/** Guarda própria: o navegador pode demorar a abrir o pedido de permissão e não chamar de volta. */
const LOCATION_TIMEOUT_MS = 3000;
const COORDINATE_DECIMALS = 5;
const MAX_ACCURACY_METERS = 100000;

function roundCoordinate(value: number): number {
  const factor = 10 ** COORDINATE_DECIMALS;
  return Math.round(value * factor) / factor;
}

function isLatitude(value: number): boolean {
  return Number.isFinite(value) && value >= -90 && value <= 90;
}

function isLongitude(value: number): boolean {
  return Number.isFinite(value) && value >= -180 && value <= 180;
}

function accuracyOf(value: unknown): number | undefined {
  return typeof value === "number" && Number.isFinite(value) && value >= 0 && value <= MAX_ACCURACY_METERS ? value : undefined;
}

/** Valida e arredonda a posição lida. Coordenada fora de faixa invalida a leitura inteira. */
function locationFromCoords(coords: GeolocationCoordinates | undefined): CheckInLocation | undefined {
  const latitude = coords?.latitude;
  const longitude = coords?.longitude;
  if (typeof latitude !== "number" || typeof longitude !== "number") return undefined;
  if (!isLatitude(latitude) || !isLongitude(longitude)) return undefined;

  const accuracyMeters = accuracyOf(coords?.accuracy);
  return {
    latitude: roundCoordinate(latitude),
    longitude: roundCoordinate(longitude),
    ...(accuracyMeters === undefined ? {} : { accuracyMeters }),
  };
}

/**
 * Localização do operador na portaria (REQ18, melhor esforço). Nunca lança e nunca rejeita: negação, tempo esgotado,
 * navegador sem geolocalização ou posição fora de faixa devolvem `undefined`, e a leitura segue sem localização.
 */
export function collectCheckInLocation(geo: GeolocationLike | undefined): Promise<CheckInLocation | undefined> {
  return new Promise((resolve) => {
    let settled = false;
    const settle = (value: CheckInLocation | undefined) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      resolve(value);
    };
    const timer = setTimeout(() => settle(undefined), LOCATION_TIMEOUT_MS);

    try {
      if (!geo) return settle(undefined);
      geo.getCurrentPosition(
        (position) => {
          try {
            settle(locationFromCoords(position?.coords));
          } catch {
            settle(undefined);
          }
        },
        () => settle(undefined),
        LOCATION_OPTIONS,
      );
    } catch {
      settle(undefined);
    }
  });
}
