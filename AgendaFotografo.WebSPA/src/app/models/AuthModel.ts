import { AcessoAviso } from 'app/models/enums/AcessoAviso';
// Resposta de POST /api/Auth/Login (nomes exatos do C#: LoginResponse).
export interface AuthModel {
    Token: string;
    ExpiraEm: string;
    Id: string;
    FullName: string;
    Email: string;
    /** `Admin`, `Assinante` ou `Fotografo`: define a área (rota) do SPA. */
    Role: string;
    /** Senha inicial ou temporária: o SPA exige a troca antes de usar o sistema. */
    ExigirTrocaSenha: boolean;
    /** Nome do assinante (só perfil Assinante; null para o Admin). */
    AssinanteNome?: string | null;
    /** false = conta que entra só pelo Google (sem senha para alterar). */
    TemSenha?: boolean;
    /** Plano 24: nome do plano (só Assinante; null = Gratuito, Admin ou conta sem plano). */
    PlanoNome?: string | null;
    /** Plano 24: módulos liberados (ModuloPlano). null para Admin e Fotografo; [] = Assinante só com a base. */
    Modulos?: number[] | null;
    /** Plano 30: tipo do plano (TipoPlano: 1 Individual, 2 Organizador). null para Admin, Fotografo e login pendente. */
    PlanoTipo?: number | null;
    /** Plano 33: o pagamento está configurado no servidor (false para Admin, Fotografo e login pendente). */
    PagamentoDisponivel?: boolean;
    /** Plano 35: conta sem teste e sem pagamento. */
    AcessoBloqueado?: boolean;
    /** Plano 35: aviso antes do bloqueio (AcessoAviso). */
    AcessoAviso?: AcessoAviso | null;
    /** Plano 35: último dia liberado, "AAAA-MM-DD". */
    AcessoAte?: string | null;
    /** Cadastro manual/login com e-mail por confirmar: Token vem vazio e só Email e os dois campos abaixo valem. */
    ConfirmacaoPendente?: boolean;
    EnvioFalhou?: boolean;
    ReenviarEmSegundos?: number;
}
