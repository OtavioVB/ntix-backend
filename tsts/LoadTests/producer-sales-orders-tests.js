import http from "k6/http";
import { check } from "k6";
import { Rate, Trend } from "k6/metrics";

// Carga da listagem de vendas do produtor (REQ17). Escrita, não executada: precisa da API no ar e de usuários de produtora com vendas pagas.
// Perfil moderado do requisito (30 VUs, p95 < 500 ms), "a confirmar". Variáveis: BASE_URL e PRODUCERS (JSON: [{"slug": "...", "token": "..."}, ...]).

const BASE_URL = __ENV.BASE_URL;
const PRODUCERS = JSON.parse(__ENV.PRODUCERS || "[]");

const listFailRate = new Rate("producer_sales_orders_list_fail");
const listDuration = new Trend("producer_sales_orders_list_duration", true);

export const options = {
    scenarios: {
        producer_sales_orders: {
            executor: "ramping-vus",
            startVUs: 0,
            stages: [
                { duration: "1m", target: 30 },
                { duration: "3m", target: 30 },
                { duration: "30s", target: 0 },
            ],
            gracefulRampDown: "30s",
        },
    },
    thresholds: {
        producer_sales_orders_list_duration: ["p(95)<500"], // a confirmar
        producer_sales_orders_list_fail: ["rate<0.01"], // a confirmar
    },
};

export default function () {
    const producer = PRODUCERS[Math.floor(Math.random() * PRODUCERS.length)];
    const headers = {
        Authorization: `Bearer ${producer.token}`,
        "X-Correlation-Id": `${__VU}-${__ITER}-${Date.now()}`,
        "X-Origin-Service": "load-tests",
        "X-Requested-At": new Date().toISOString(),
    };

    const firstPage = http.get(`${BASE_URL}/api/v1/producers/${producer.slug}/sales/orders?page=1&pageSize=20`, { headers });
    const filtered = http.get(`${BASE_URL}/api/v1/producers/${producer.slug}/sales/orders?orderCode=NX7K&page=1&pageSize=20`, { headers });

    listDuration.add(firstPage.timings.duration);
    listDuration.add(filtered.timings.duration);

    const ok = check(firstPage, {
        "[ProducerSales][List] Status 200": (r) => r.status === 200,
        "[ProducerSales][List] Header X-Total-Items": (r) => r.headers["X-Total-Items"] !== undefined,
    }) && check(filtered, {
        "[ProducerSales][Filter] Status 200": (r) => r.status === 200,
    });

    listFailRate.add(!ok);
}
