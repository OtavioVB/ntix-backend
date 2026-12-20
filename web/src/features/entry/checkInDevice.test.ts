import { afterEach, describe, expect, it, vi } from "vitest";
import { collectCheckInDevice, deviceFromUserAgent, type NavigatorLike } from "./checkInDevice";

const ANDROID_CHROME = "Mozilla/5.0 (Linux; Android 14; SM-S918B Build/UP1A.231005.007) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.6778.135 Mobile Safari/537.36";
const ANDROID_REDUCED = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";
const IPHONE_SAFARI = "Mozilla/5.0 (iPhone; CPU iPhone OS 17_2 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.2 Mobile/15E148 Safari/604.1";

afterEach(() => {
  vi.useRealTimers();
});

describe("deviceFromUserAgent (queda sem userAgentData)", () => {
  it("Android com Chrome: navegador, versão, sistema e modelo", () => {
    expect(deviceFromUserAgent(ANDROID_CHROME)).toEqual({
      browserName: "Chrome",
      browserVersion: "131.0.6778.135",
      operatingSystem: "Android",
      operatingSystemVersion: "14",
      deviceModel: "SM-S918B",
    });
  });

  it("iPhone com Safari: Apple, iPhone e versão do iOS com ponto", () => {
    expect(deviceFromUserAgent(IPHONE_SAFARI)).toEqual({
      browserName: "Safari",
      browserVersion: "17.2",
      operatingSystem: "iOS",
      operatingSystemVersion: "17.2",
      deviceBrand: "Apple",
      deviceModel: "iPhone",
    });
  });

  it("modelo genérico do Android reduzido não vai para o pedido", () => {
    const device = deviceFromUserAgent(ANDROID_REDUCED);
    expect(device.operatingSystem).toBe("Android");
    expect(device).not.toHaveProperty("deviceModel");
  });

  it("texto que não se entende devolve vazio", () => {
    expect(deviceFromUserAgent("algo estranho")).toEqual({});
  });
});

describe("collectCheckInDevice", () => {
  it("sem userAgentData, usa o user-agent", async () => {
    await expect(collectCheckInDevice({ userAgent: ANDROID_CHROME })).resolves.toMatchObject({ browserName: "Chrome", deviceModel: "SM-S918B" });
  });

  it("com userAgentData, a marca e a versão vêm das listas e a alta entropia completa o modelo", async () => {
    const nav: NavigatorLike = {
      userAgent: ANDROID_CHROME,
      userAgentData: {
        brands: [{ brand: "Not A;Brand", version: "99" }, { brand: "Chromium", version: "131" }, { brand: "Google Chrome", version: "131" }],
        platform: "Android",
        getHighEntropyValues: async () => ({ model: "SM-S918B", platformVersion: "14.0.0", fullVersionList: [{ brand: "Google Chrome", version: "131.0.6778.135" }] }),
      },
    };

    await expect(collectCheckInDevice(nav)).resolves.toEqual({
      browserName: "Chrome",
      browserVersion: "131.0.6778.135",
      operatingSystem: "Android",
      operatingSystemVersion: "14.0.0",
      deviceModel: "SM-S918B",
    });
  });

  it("alta entropia rejeitada não lança: fica o que já se sabe", async () => {
    const nav: NavigatorLike = {
      userAgent: ANDROID_CHROME,
      userAgentData: {
        brands: [{ brand: "Google Chrome", version: "131" }],
        platform: "Android",
        getHighEntropyValues: async () => { throw new Error("negado"); },
      },
    };

    await expect(collectCheckInDevice(nav)).resolves.toMatchObject({ browserName: "Chrome", operatingSystem: "Android" });
  });

  it("alta entropia que demora não trava a portaria", async () => {
    vi.useFakeTimers();
    const nav: NavigatorLike = {
      userAgent: IPHONE_SAFARI,
      userAgentData: { brands: [{ brand: "Google Chrome", version: "131" }], platform: "Android", getHighEntropyValues: () => new Promise(() => undefined) },
    };

    const pending = collectCheckInDevice(nav);
    await vi.advanceTimersByTimeAsync(900);

    await expect(pending).resolves.toMatchObject({ browserName: "Chrome", browserVersion: "131", operatingSystem: "Android" });
  });

  it("sem nada reconhecível, devolve vazio e nunca lança", async () => {
    await expect(collectCheckInDevice({})).resolves.toEqual({});
    await expect(collectCheckInDevice({ userAgentData: { getHighEntropyValues: () => { throw new Error("x"); } } })).resolves.toEqual({});
  });
});
