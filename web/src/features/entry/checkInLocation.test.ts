import { afterEach, describe, expect, it, vi } from "vitest";
import { collectCheckInLocation, type GeolocationLike } from "./checkInLocation";

type Success = (position: { coords: { latitude: number; longitude: number; accuracy?: number } }) => void;

/** Dublê de `navigator.geolocation` que responde com a posição dada. */
function geoAnswering(coords: { latitude: number; longitude: number; accuracy?: number }): GeolocationLike {
  return { getCurrentPosition: vi.fn((success: Success) => success({ coords })) } as unknown as GeolocationLike;
}

afterEach(() => {
  vi.useRealTimers();
});

describe("collectCheckInLocation (REQ18, melhor esforço)", () => {
  it("negação de permissão devolve undefined", async () => {
    const geo = { getCurrentPosition: vi.fn((_ok: Success, error: (e: { code: number }) => void) => error({ code: 1 })) } as unknown as GeolocationLike;
    await expect(collectCheckInLocation(geo)).resolves.toBeUndefined();
  });

  it("timeout do navegador devolve undefined", async () => {
    const geo = { getCurrentPosition: vi.fn((_ok: Success, error: (e: { code: number }) => void) => error({ code: 3 })) } as unknown as GeolocationLike;
    await expect(collectCheckInLocation(geo)).resolves.toBeUndefined();
  });

  it("sem resposta nenhuma, a guarda de 15 s devolve undefined", async () => {
    vi.useFakeTimers();
    const geo = { getCurrentPosition: vi.fn() } as unknown as GeolocationLike;
    const pending = collectCheckInLocation(geo);
    await vi.advanceTimersByTimeAsync(15000);
    await expect(pending).resolves.toBeUndefined();
  });

  it("navegador sem geolocalização (indisponível) devolve undefined", async () => {
    await expect(collectCheckInLocation(undefined)).resolves.toBeUndefined();
  });

  it("geolocalização que lança na chamada devolve undefined sem propagar", async () => {
    const geo = { getCurrentPosition: () => { throw new Error("boom"); } } as unknown as GeolocationLike;
    await expect(collectCheckInLocation(geo)).resolves.toBeUndefined();
  });

  it.each([
    ["latitude acima de 90", { latitude: 91, longitude: 0 }],
    ["latitude abaixo de -90", { latitude: -90.00001, longitude: 0 }],
    ["longitude acima de 180", { latitude: 0, longitude: 180.5 }],
    ["longitude abaixo de -180", { latitude: 0, longitude: -181 }],
    ["latitude não finita", { latitude: Number.NaN, longitude: 0 }],
  ])("fora de faixa (%s) devolve undefined", async (_, coords) => {
    await expect(collectCheckInLocation(geoAnswering(coords))).resolves.toBeUndefined();
  });

  it("arredonda para 5 casas decimais", async () => {
    await expect(collectCheckInLocation(geoAnswering({ latitude: -23.5505199, longitude: -46.6333094 }))).resolves.toEqual({
      latitude: -23.55052,
      longitude: -46.63331,
    });
  });

  it("accuracy válida entra; não finita, negativa ou acima de 100000 fica de fora", async () => {
    await expect(collectCheckInLocation(geoAnswering({ latitude: 1, longitude: 2, accuracy: 12.345678 }))).resolves.toEqual({
      latitude: 1,
      longitude: 2,
      accuracyMeters: 12.345678,
    });
    for (const accuracy of [Number.NaN, -1, 100001]) {
      const location = await collectCheckInLocation(geoAnswering({ latitude: 1, longitude: 2, accuracy }));
      expect(location).toEqual({ latitude: 1, longitude: 2 });
    }
  });

  it("usa enableHighAccuracy false, timeout 15000 e maximumAge 60000", async () => {
    const geo = geoAnswering({ latitude: 1, longitude: 2 });
    await collectCheckInLocation(geo);
    expect(geo.getCurrentPosition).toHaveBeenCalledWith(expect.any(Function), expect.any(Function), {
      enableHighAccuracy: false,
      timeout: 15000,
      maximumAge: 60000,
    });
  });
});
