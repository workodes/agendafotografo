// Plano 27: depois da troca de plano da conta Gratuito, o modal grava o nome do plano nesta chave do sessionStorage e leva a pessoa ao /sign-in;
// a tela de login lê e APAGA a chave para mostrar o aviso. Vai por sessionStorage (e não pela URL) porque um 401 de requisição em andamento
// pode recarregar a página antes da navegação. Só o nome do plano: nunca senha, código ou token.
export const CHAVE_PLANO_ALTERADO = 'agf_plano_alterado';
