import http from "k6/http";
import exec from "k6/execution";
import { check } from "k6";
import { Rate, Trend } from "k6/metrics";

// Check-in na portaria (REQ18): cada iteração valida um ingresso distinto num evento em andamento, no pico de abertura.
// Um ingresso só entra uma vez (RN5): a lista de códigos precisa ter pelo menos tantos ingressos válidos quanto iterações.
// Perfil provisório, espelhando producers-events-sales-tests.js (50 VUs, p95 abaixo de 500 ms, menos de 1% de erros).
// Os números de carga e os thresholds vêm do usuário; confirmar antes de considerar o perfil definitivo.
//
// Prepare o evento com o início já passado e a janela de check-in aberta, e gere os códigos com o pedido pago.
// k6 run -e BASE_URL=http://localhost:8080 -e SLUG=produtora-x -e EVENT_ID=<guid> -e ACCESS_TOKEN=eyJ... -e TICKET_CODES=A1B2C3D4E5F6,... tsts/LoadTests/producers-check-ins-tests.js

const checkInFailRate = new Rate("check_in_fail");
const checkInDuration = new Trend("check_in_duration", true);

const BASE_URL = __ENV.BASE_URL;
const SLUG = __ENV.SLUG;
const EVENT_ID = __ENV.EVENT_ID;
const ACCESS_TOKEN = __ENV.ACCESS_TOKEN;
const TICKET_CODES = (__ENV.TICKET_CODES || "").split(",").filter((code) => code.length > 0);

const DEVICE = {
    browserName: "Chrome",
    browserVersion: "131.0",
    operatingSystem: "Android",
    operatingSystemVersion: "14",
    deviceBrand: "Samsung",
    deviceModel: "SM-S918B",
};

export const options = {
    scenarios: {
        check_in_opening_peak: {
            executor: "ramping-vus",
            startVUs: 0,
            stages: [
                { duration: "30s", target: 50 },
                { duration: "2m", target: 50 },
                { duration: "30s", target: 0 },
            ],
            gracefulRampDown: "30s",
        },
    },
    thresholds: {
        http_req_duration: ["p(95)<500"],
        check_in_fail: ["rate<0.01"],
    },
};

function buildCorrelationId() {
    return "xxxxxxxx-xxxx-4xxx-8xxx-xxxxxxxxxxxx".replace(/x/g, () => Math.floor(Math.random() * 16).toString(16));
}

function buildHeaders() {
    return {
        "Content-Type": "application/json",
        Authorization: `Bearer ${ACCESS_TOKEN}`,
        "X-Correlation-Id": buildCorrelationId(),
        "X-Origin-Service": "k6-load-tests",
        "X-Requested-At": new Date().toISOString(),
    };
}

export default function () {
    // Cada iteração do teste pega um código diferente: o ingresso que já entrou volta 409 TICKET_ALREADY_USED.
    const ticketCode = TICKET_CODES[exec.scenario.iterationInTest];

    if (!ticketCode) {
        return;
    }

    const response = http.post(
        `${BASE_URL}/api/v1/producers/${SLUG}/events/${EVENT_ID}/check-ins`,
        JSON.stringify({ ticketCode, device: DEVICE }),
        { headers: buildHeaders() },
    );

    const ok = check(response, {
        "[CheckIn][Request] Status 200": (r) => r.status === 200,
    });

    checkInFailRate.add(!ok);
    checkInDuration.add(response.timings.duration);
}
