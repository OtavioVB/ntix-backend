import type { ReactElement } from "react";
import { Navigate, Route, Routes } from "react-router-dom";
import { overviewSegment, panelPath } from "../../producer/paths";
import { useProducerSession } from "../../producer/session";
import { ApprovalPage } from "./ApprovalPage";
import { isRealApi } from "../../api/mode";
import { EventsPage } from "./EventsPage";
import { ProducerEventCreatePage, ProducerEventDetailPage, ProducerEventEditPage, ProducerEventsListPage } from "./RealEventsPages";
import { RealEntryPage } from "./RealEntryPages";
import { RealPlanPage } from "./RealFinancePages";
import { IntegrationsPage } from "./IntegrationsPage";
import { LOCKED_DOMAINS, LockedPage } from "./LockedPage";
import { OverviewPage } from "./OverviewPage";
import { PanelLayout } from "./PanelLayout";
import { TeamPage } from "./TeamPage";
import { TicketeriaPage } from "./TicketeriaPage";
import { DashboardPage } from "./production/DashboardPage";
import { EventDetailPage, EventFormPage, EventsListPage } from "./production/EventsPages";
import { EntryPage } from "./production/EntryPage";
import { ChargesPage, PlanPage, WalletPage } from "./production/FinancePages";
import { CustomersPage, SalesPage } from "./production/SalesPages";
import { SalesRealPage } from "./production/SalesRealPage";
import { SalesOrderDetailDemoPage, SalesOrderDetailPage } from "./production/SalesOrderDetailPage";
import { SalesTicketDemoPage, SalesTicketPage } from "./production/SalesTicketPage";

/** Antes da aprovação, o ensaio. Depois, a plataforma de verdade. */
function ByStatus({ rehearsal, production }: { rehearsal: ReactElement; production: ReactElement }) {
  const { session } = useProducerSession();
  return session.status === "ACTIVE" ? production : rehearsal;
}

const toEvents = <Navigate to={panelPath("eventos")} replace />;
const overview = <ByStatus rehearsal={<OverviewPage />} production={<DashboardPage />} />;
const overviewPath = overviewSegment();

export default function PanelRoutes() {
  return (
    <Routes>
      <Route element={<PanelLayout />}>
        {/* No subdomínio do produtor, a raiz é o cadastro: a visão geral ganha caminho próprio. */}
        {overviewPath ? <Route path={overviewPath} element={overview} /> : <Route index element={overview} />}
        {/* Com ?api=real, a aba fala com a API (REQ9, REQ14) em qualquer situação da produtora: o rascunho não depende da aprovação. */}
        {isRealApi() ? (
          <>
            <Route path="eventos" element={<ProducerEventsListPage />} />
            <Route path="eventos/novo" element={<ProducerEventCreatePage />} />
            <Route path="eventos/:eventId" element={<ProducerEventDetailPage />} />
            <Route path="eventos/:eventId/editar" element={<ProducerEventEditPage />} />
            {/* Vendas com a API real (REQ17): filtros e página na URL, valor e total de cada pedido pago. */}
            <Route path="vendas" element={<SalesRealPage />} />
            {/* Detalhe de um pedido (RQ#0001): consulta sob demanda, CPF ofuscado pela API. */}
            <Route path="vendas/:orderCode/detalhes" element={<SalesOrderDetailPage />} />
            {/* Ingresso emitido, aberto pelo link do pedido (contrato v3). */}
            <Route path="vendas/:orderCode/ingressos/:ticketId" element={<SalesTicketPage />} />
            {/* Portaria com a API (REQ18): cada leitura chama o check-in e só segue depois do OK da equipe. */}
            <Route path="portaria" element={<RealEntryPage />} />
            {/* Plano vigente com a API (REQ19, RN7): existe desde o cadastro, então não depende da aprovação. */}
            <Route path="plano" element={<RealPlanPage />} />
          </>
        ) : (
          <>
            <Route path="eventos" element={<ByStatus rehearsal={<EventsPage />} production={<EventsListPage />} />} />
            <Route path="eventos/novo" element={<ByStatus rehearsal={toEvents} production={<EventFormPage />} />} />
            <Route path="eventos/:eventId" element={<ByStatus rehearsal={toEvents} production={<EventDetailPage />} />} />
            <Route path="vendas" element={<ByStatus rehearsal={<LockedPage domain={LOCKED_DOMAINS.vendas} />} production={<SalesPage />} />} />
            {/* Detalhe do pedido na demonstração: mesma visão da API, com os pedidos locais. */}
            <Route path="vendas/:orderCode/detalhes" element={<SalesOrderDetailDemoPage />} />
            <Route path="vendas/:orderCode/ingressos/:ticketId" element={<SalesTicketDemoPage />} />
            <Route path="portaria" element={<ByStatus rehearsal={<LockedPage domain={LOCKED_DOMAINS.portaria} />} production={<EntryPage />} />} />
            <Route path="plano" element={<ByStatus rehearsal={<LockedPage domain={LOCKED_DOMAINS.plano} />} production={<PlanPage />} />} />
          </>
        )}
        <Route path="clientes" element={<ByStatus rehearsal={<LockedPage domain={LOCKED_DOMAINS.clientes} />} production={<CustomersPage />} />} />
        {/* Afiliados fora desta fase de lançamento: a rota volta para a visão geral, sem cortina nem tela. */}
        <Route path="afiliados" element={<Navigate to={panelPath()} replace />} />
        <Route path="carteira" element={<ByStatus rehearsal={<LockedPage domain={LOCKED_DOMAINS.carteira} />} production={<WalletPage />} />} />
        <Route path="cobrancas" element={<ByStatus rehearsal={<LockedPage domain={LOCKED_DOMAINS.cobrancas} />} production={<ChargesPage />} />} />
        <Route path="ticketeria" element={<TicketeriaPage />} />
        <Route path="equipe" element={<TeamPage />} />
        <Route path="integracoes" element={<IntegrationsPage />} />
        <Route path="aprovacao" element={<ApprovalPage />} />
        <Route path="*" element={<Navigate to={panelPath()} replace />} />
      </Route>
    </Routes>
  );
}
