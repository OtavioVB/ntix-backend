import type { CheckInDevice } from "../../api/checkIns";

/** Parte do `navigator` usada pela coleta. Tipo próprio: nem todo navegador tem `userAgentData`. */
type UADataBrand = { brand: string; version: string };
type UserAgentData = {
  brands?: UADataBrand[];
  platform?: string;
  getHighEntropyValues?: (hints: string[]) => Promise<object>;
};
export type NavigatorLike = { userAgent?: string; userAgentData?: UserAgentData };

const HIGH_ENTROPY_HINTS = ["model", "platformVersion", "fullVersionList"];
/** A coleta de alta entropia não pode atrasar a portaria: passou disso, vale o que já se sabe. */
const HIGH_ENTROPY_TIMEOUT_MS = 800;
const NOT_A_BRAND = /not.?a.?brand|chromium/i;
/** Modelo genérico que o Chrome manda no Android quando reduz o user-agent. */
const GENERIC_MODEL = "K";

const BROWSERS: [RegExp, string][] = [
  [/Edg(?:e|A|iOS)?\/(\d[\d.]*)/, "Edge"],
  [/OPR\/(\d[\d.]*)/, "Opera"],
  [/SamsungBrowser\/(\d[\d.]*)/, "Samsung Internet"],
  [/Firefox\/(\d[\d.]*)/, "Firefox"],
  [/FxiOS\/(\d[\d.]*)/, "Firefox"],
  [/CriOS\/(\d[\d.]*)/, "Chrome"],
  [/Chrome\/(\d[\d.]*)/, "Chrome"],
];

/** Safari escreve "Version/<versão>" antes de "Safari". Lido sem regex: o texto é curto e a ordem é fixa. */
function safariFromUserAgent(userAgent: string): { name: string; version: string } | undefined {
  const label = "Version/";
  const start = userAgent.indexOf(label);
  if (start < 0) return undefined;
  const version = userAgent.slice(start + label.length).split(/[^\d.]/, 1)[0];
  if (!/^\d/.test(version) || !userAgent.includes("Safari", start)) return undefined;
  return { name: "Safari", version };
}

function browserFromUserAgent(userAgent: string): { name: string; version: string } | undefined {
  const known = BROWSERS.map(([pattern, name]) => ({ name, match: pattern.exec(userAgent) })).find((item) => item.match);
  if (known?.match) return { name: known.name, version: known.match[1] };
  return safariFromUserAgent(userAgent);
}

/** Modelo do Android: o texto entre "Android <versão>; " e "Build/" ou ")". Sem esse fim, não há modelo. */
function androidModel(userAgent: string): string | undefined {
  const semi = userAgent.indexOf(";", userAgent.indexOf("Android "));
  if (semi < 0) return undefined;
  const rest = userAgent.slice(semi + 1);
  const stop = rest.search(/Build\/|\)|;/);
  if (stop < 0 || rest[stop] === ";") return undefined;
  return rest.slice(0, stop).trim() || undefined;
}

/** Queda para quando não há `userAgentData`: só o que o texto do user-agent diz com segurança. */
export function deviceFromUserAgent(userAgent: string): CheckInDevice {
  const device: CheckInDevice = {};
  const browser = browserFromUserAgent(userAgent);
  if (browser) {
    device.browserName = browser.name;
    device.browserVersion = browser.version;
  }

  const android = /Android (\d[\d.]*)/.exec(userAgent);
  const ios = /(?:iPhone|iPad|iPod).*? OS (\d+(?:_\d+)*) like Mac OS X/.exec(userAgent);
  const mac = /Mac OS X (\d+(?:[_.]\d+)*)/.exec(userAgent);
  const windows = /Windows NT (\d+(?:\.\d+)?)/.exec(userAgent);
  if (android) {
    device.operatingSystem = "Android";
    device.operatingSystemVersion = android[1];
    const model = androidModel(userAgent);
    if (model && model !== GENERIC_MODEL) device.deviceModel = model;
  } else if (ios) {
    device.operatingSystem = "iOS";
    device.operatingSystemVersion = ios[1].replaceAll("_", ".");
    device.deviceBrand = "Apple";
    device.deviceModel = /iPad/.test(userAgent) ? "iPad" : "iPhone";
  } else if (mac) {
    device.operatingSystem = "macOS";
    device.operatingSystemVersion = mac[1].replaceAll("_", ".");
  } else if (windows) {
    device.operatingSystem = "Windows";
    device.operatingSystemVersion = windows[1];
  } else if (/Linux/.test(userAgent)) {
    device.operatingSystem = "Linux";
  }
  return device;
}

/** Marca do navegador sem o ruído: "Google Chrome" vira "Chrome"; "Chromium" e a marca de sortimento ficam de fora. */
function browserBrand(brands: UADataBrand[] | undefined): UADataBrand | undefined {
  const brand = brands?.find((item) => !NOT_A_BRAND.test(item.brand));
  return brand && { brand: brand.brand.replace(/^Google /, ""), version: brand.version };
}

function deviceFromLowEntropy(data: UserAgentData): CheckInDevice {
  const brand = browserBrand(data.brands);
  return {
    ...(brand ? { browserName: brand.brand, browserVersion: brand.version } : {}),
    ...(data.platform ? { operatingSystem: data.platform } : {}),
  };
}

function deviceFromHighEntropy(source: object): CheckInDevice {
  const values = source as Record<string, unknown>;
  const text = (key: string) => (typeof values[key] === "string" && values[key] !== "" ? (values[key] as string) : undefined);
  const list = Array.isArray(values.fullVersionList) ? (values.fullVersionList as UADataBrand[]) : undefined;
  const brand = browserBrand(list);
  const model = text("model");
  return {
    ...(brand ? { browserName: brand.brand, browserVersion: brand.version } : {}),
    ...(text("platformVersion") ? { operatingSystemVersion: text("platformVersion") } : {}),
    ...(model && model !== GENERIC_MODEL ? { deviceModel: model } : {}),
  };
}

/** Resolve com `undefined` se a promessa demorar ou falhar: a portaria não espera por dado do aparelho. */
function withTimeout<T>(promise: Promise<T>, ms: number): Promise<T | undefined> {
  let timer: ReturnType<typeof setTimeout> | undefined;
  const timeout = new Promise<undefined>((resolve) => {
    timer = setTimeout(() => resolve(undefined), ms);
  });
  return Promise.race([promise.catch(() => undefined), timeout]).finally(() => clearTimeout(timer));
}

/** Campo sem valor vai fora do pedido (a API descarta o que não entende). */
function compact(device: CheckInDevice): CheckInDevice {
  return Object.fromEntries(Object.entries(device).filter(([, value]) => typeof value === "string" && value !== "")) as CheckInDevice;
}

/**
 * Dados do aparelho para o check-in (REQ18). Melhor esforço: nunca lança, nunca passa de HIGH_ENTROPY_TIMEOUT_MS
 * e, sem `userAgentData`, usa o `userAgent`. O que falhar some do pedido; sem nada, devolve `{}`.
 */
export async function collectCheckInDevice(nav: NavigatorLike = typeof navigator === "undefined" ? {} : navigator): Promise<CheckInDevice> {
  try {
    const fromText = deviceFromUserAgent(nav.userAgent ?? "");
    const data = nav.userAgentData;
    if (!data) return compact(fromText);

    const fromLow = deviceFromLowEntropy(data);
    const high = typeof data.getHighEntropyValues === "function"
      ? await withTimeout(data.getHighEntropyValues(HIGH_ENTROPY_HINTS), HIGH_ENTROPY_TIMEOUT_MS)
      : undefined;
    return compact({ ...fromText, ...fromLow, ...(high ? deviceFromHighEntropy(high) : {}) });
  } catch {
    return {};
  }
}
