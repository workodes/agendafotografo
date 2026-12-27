import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { JwtHelperService } from '@auth0/angular-jwt';
import { AuthUtils } from 'app/core/auth/auth.utils';
import { ApiResponse } from 'app/models/ApiResponse';
import { AuthModel } from 'app/models/AuthModel';
import { CadastroGoogleModel } from 'app/models/DTOs/requests/CadastroGoogleModel';
import { CadastroModel } from 'app/models/DTOs/requests/CadastroModel';
import { ConfirmarEmailModel } from 'app/models/DTOs/requests/ConfirmarEmailModel';
import { CorrigirEmailModel } from 'app/models/DTOs/requests/CorrigirEmailModel';
import { EsqueciSenhaModel } from 'app/models/DTOs/requests/EsqueciSenhaModel';
import { ReenviarCodigoModel } from 'app/models/DTOs/requests/ReenviarCodigoModel';
import { DefinirSenhaModel } from 'app/models/DTOs/requests/DefinirSenhaModel';
import { RedefinirSenhaModel } from 'app/models/DTOs/requests/RedefinirSenhaModel';
import { CodigoEnvioResponse } from 'app/models/DTOs/responses/CodigoEnvio';
import { ConfiguracaoLogin } from 'app/models/DTOs/responses/ConfiguracaoLogin';
import { LoginGoogleResponse } from 'app/models/DTOs/responses/LoginGoogleResponse';
import { TesteGratis } from 'app/models/DTOs/responses/TesteGratis';
import { Usuario } from 'app/models/entities/Usuario';
import { ChatService } from 'app/services/chat.service';
import { environment } from 'environments/environment';
import { map, Observable, of, throwError } from 'rxjs';
import { ROLE_NAMES } from '../constants/RoleNames';
import { ModuloPlano } from 'app/models/enums/ModuloPlano';
import { PlanoModuloService, ROTA_AGENDA_ASSINANTE } from '../services/plano-modulo.service';
import { UpgradePlanoService } from '../services/upgrade-plano.service';
import { UsuarioService } from '../services/usuario.service';

/** Resultado de Login/Cadastrar: entrou na sessão ou a confirmação do e-mail está pendente (sem sessão). */
export type ResultadoAcesso =
    | { pendente: false }
    | { pendente: true; Email: string; EnvioFalhou: boolean; ReenviarEmSegundos: number };

// Nome da claim de role no JWT da API (ClaimTypes.Role, sem remapeamento).
const CLAIM_ROLE = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';

@Injectable({
    providedIn: 'root'
})
export class AuthService {
    private _authenticated: boolean = false;
    private jwtHelper: JwtHelperService = new JwtHelperService();

    constructor(
        private httpClient: HttpClient,
        private userService: UsuarioService,
        private chatService: ChatService,
        private planoModulo: PlanoModuloService,
        private upgradePlano: UpgradePlanoService,
    ) { }

    set accessToken(token: string) {
        localStorage.setItem('accessToken', token);
    }

    get accessToken(): string {
        return localStorage.getItem('accessToken') ?? '';
    }

    get rememberedEmail(): string {
        return localStorage.getItem('rememberedEmail') ?? '';
    }

    signIn(credentials: { email: string; password: string; rememberMe?: boolean }): Observable<ResultadoAcesso> {
        if (this._authenticated)
            return throwError(() => 'O usuário já está logado.');

        // A API espera os nomes exatos do C# (LoginModel: Email, Password).
        const body = { Email: credentials.email, Password: credentials.password };

        return this.httpClient.post<AuthModel>(environment.Auth.login, body).pipe(
            map(response => {
                // "Lembrar-me" só guarda o e-mail para pré-preencher o próximo login (a senha foi aceita nos dois casos).
                if (credentials.rememberMe)
                    localStorage.setItem('rememberedEmail', credentials.email);
                else
                    localStorage.removeItem('rememberedEmail');

                return this.resultado(response);
            }),
        );
    }

    /** Configuração pública da tela de login: Client ID do Google (nulo = sem botão) e dias grátis. */
    ConfiguracaoLogin(): Observable<ConfiguracaoLogin> {
        return this.httpClient.get<ConfiguracaoLogin>(environment.Auth.configuracaoLogin);
    }

    /** Autocadastro com e-mail e senha: devolve a sessão ou, com o e-mail ligado, a confirmação pendente. */
    Cadastrar(body: CadastroModel): Observable<ResultadoAcesso> {
        if (this._authenticated)
            return throwError(() => 'O usuário já está logado.');
        return this.httpClient.post<AuthModel>(environment.Auth.cadastrar, body).pipe(map(r => this.resultado(r)));
    }

    /** Confirma o e-mail com o código e abre a sessão. */
    ConfirmarEmail(body: ConfirmarEmailModel): Observable<boolean> {
        if (this._authenticated)
            return throwError(() => 'O usuário já está logado.');
        return this.httpClient.post<AuthModel>(environment.Auth.confirmarEmail, body).pipe(map(r => this.registrarSessao(r)));
    }

    ReenviarCodigo(body: ReenviarCodigoModel): Observable<CodigoEnvioResponse> {
        return this.httpClient.post<CodigoEnvioResponse>(environment.Auth.reenviarCodigo, body);
    }

    CorrigirEmail(body: CorrigirEmailModel): Observable<CodigoEnvioResponse> {
        return this.httpClient.post<CodigoEnvioResponse>(environment.Auth.corrigirEmail, body);
    }

    /** Sempre 200 com a mesma mensagem (a API não revela se o e-mail existe). */
    EsqueciSenha(body: EsqueciSenhaModel): Observable<ApiResponse> {
        return this.httpClient.post<ApiResponse>(environment.Auth.esqueciSenha, body);
    }

    /** Troca a senha com o código e abre a sessão. */
    RedefinirSenha(body: RedefinirSenhaModel): Observable<boolean> {
        if (this._authenticated)
            return throwError(() => 'O usuário já está logado.');
        return this.httpClient.post<AuthModel>(environment.Auth.redefinirSenha, body).pipe(map(r => this.registrarSessao(r)));
    }

    /** Login pelo Google. Se PrecisaCompletar, nada foi gravado e a sessão não é aberta. */
    LoginGoogle(idToken: string): Observable<LoginGoogleResponse> {
        if (this._authenticated)
            return throwError(() => 'O usuário já está logado.');
        return this.httpClient.post<LoginGoogleResponse>(environment.Auth.loginGoogle, { IdToken: idToken }).pipe(
            map(r => {
                if (!r.PrecisaCompletar && r.Login)
                    this.registrarSessao(r.Login);
                return r;
            }),
        );
    }

    /** Conclui o autocadastro com Google (telefone e CPF/CNPJ) e abre a sessão. */
    CadastrarGoogle(body: CadastroGoogleModel): Observable<boolean> {
        if (this._authenticated)
            return throwError(() => 'O usuário já está logado.');
        return this.httpClient.post<AuthModel>(environment.Auth.cadastrarGoogle, body).pipe(map(r => this.registrarSessao(r)));
    }

    /** Situação do teste grátis do assinante logado (carregada uma vez ao montar o layout). */
    TesteGratis(): Observable<TesteGratis> {
        return this.httpClient.get<TesteGratis>(environment.Auth.testeGratis);
    }

    signOut(): Observable<any> {
        localStorage.removeItem('accessToken');
        localStorage.removeItem('usuario');
        // A conversa do assistente (sessionStorage) e o status não podem sobrar para o próximo login.
        this.chatService.Limpar(true);
        // Plano e módulos (plano 24) também não sobram para o próximo login.
        this.planoModulo.Limpar();
        // Cadeados do Gratuito (plano 27) também não sobram.
        this.upgradePlano.Limpar();
        this._authenticated = false;
        return of(true);
    }

    // O JWT é stateless e a API não tem endpoint de revalidação: a sessão é restaurada
    // a partir do token (ainda válido) e do usuário guardado no login. Se a API derrubar a
    // sessão (usuário/assinante inativo, role alterada), o próximo request volta 401 e o
    // interceptor desloga.
    check(): Observable<boolean> {
        if (this._authenticated)
            return of(true);

        if (!this.accessToken || AuthUtils.isTokenExpired(this.accessToken)) {
            this.signOut();
            return of(false);
        }

        const salvo = localStorage.getItem('usuario');
        const usuario: Usuario = salvo ? JSON.parse(salvo) : this.usuarioDoToken();
        this._authenticated = true;
        this.userService.usuario = usuario;
        return of(true);
    }

    isAuthenticated(): boolean {
        const token = this.accessToken;
        return !!token && !this.jwtHelper.isTokenExpired(token);
    }

    getUserRole(): keyof typeof ROLE_NAMES | null {
        const token = this.accessToken;
        if (!token)
            return null;

        const payload = this.jwtHelper.decodeToken(token);
        return payload?.[CLAIM_ROLE] ?? payload?.role ?? null;
    }

    // Rota inicial de cada role: /<role em minúsculas>/inicio (Admin -> /admin/inicio, Assinante -> /assinante/inicio).
    // Plano 24: o Assinante sem o módulo Início começa na Agenda (vale no NoAuthGuard, no AuthGuard, no pós-login e no /generic-error).
    getRotaInicial(): string {
        const role = this.getUserRole();
        // Plano 35: a conta bloqueada começa na tela que ela pode usar.
        if (role === ROLE_NAMES.Assinante && this.planoModulo.acessoBloqueado())
            return this.planoModulo.RotaBloqueado();
        if (role === ROLE_NAMES.Assinante && !this.planoModulo.Liberado(ModuloPlano.Inicio))
            return ROTA_AGENDA_ASSINANTE;
        return role ? `/${role.toLowerCase()}/inicio` : '/sign-in';
    }

    private usuarioDoToken(): Usuario {
        const p = this.jwtHelper.decodeToken(this.accessToken) ?? {};
        const claim = (curto: string, longo: string) => p[curto] ?? p[`http://schemas.xmlsoap.org/ws/2005/05/identity/claims/${longo}`];
        return {
            Id: claim('nameid', 'nameidentifier'),
            FullName: claim('unique_name', 'name'),
            Email: claim('email', 'emailaddress'),
            Role: this.getUserRole() ?? undefined,
        };
    }

    // Pendente nunca abre sessão (Token vazio): só devolve o que a tela precisa.
    private resultado(response: AuthModel): ResultadoAcesso {
        if (response.ConfirmacaoPendente === true)
            return {
                pendente: true,
                Email: response.Email,
                EnvioFalhou: response.EnvioFalhou === true,
                ReenviarEmSegundos: response.ReenviarEmSegundos ?? 0,
            };
        this.registrarSessao(response);
        return { pendente: false };
    }

    private registrarSessao(response: AuthModel): boolean {
        // A verificação evita sessão com perfil desconhecido pelo SPA.
        if (!Object.values(ROLE_NAMES).includes(response.Role as any))
            throw { error: 'Perfil sem acesso ao sistema.' };

        this.accessToken = response.Token;

        const usuario: Usuario = {
            Id: response.Id,
            FullName: response.FullName,
            Email: response.Email,
            Role: response.Role,
            ExigirTrocaSenha: response.ExigirTrocaSenha === true,
            AssinanteNome: response.AssinanteNome ?? null,
            // Ausente = tem senha (sessões anteriores à entrega do autocadastro).
            TemSenha: response.TemSenha !== false,
            // Plano 24: só para a rota inicial ficar síncrona (recarregados a cada entrada no app; a API é quem manda).
            PlanoNome: response.PlanoNome ?? null,
            Modulos: Array.isArray(response.Modulos) ? response.Modulos : null,
            // Plano 30: tipo do plano (Individual não vê equipe, organizador, escala etc.).
            PlanoTipo: response.PlanoTipo ?? null,
            // Plano 33: item "Minha assinatura" no menu.
            PagamentoDisponivel: response.PagamentoDisponivel === true,
            // Plano 35: bloqueio e aviso por falta de pagamento.
            AcessoBloqueado: response.AcessoBloqueado === true,
            AcessoAviso: response.AcessoAviso ?? null,
            AcessoAte: response.AcessoAte ?? null,
        };
        localStorage.setItem('usuario', JSON.stringify(usuario));
        this.planoModulo.Definir(usuario.PlanoNome ?? null, usuario.Modulos ?? null, usuario.PlanoTipo ?? null, usuario.PagamentoDisponivel, usuario, false);

        this._authenticated = true;
        this.userService.usuario = usuario;
        return true;
    }

    /**
     * Zera o flag de troca obrigatória (após AlterarSenha com sucesso): atualiza o localStorage e o `usuario$`.
     */
    ConcluirTrocaSenha(): void {
        const salvo = localStorage.getItem('usuario');
        if (!salvo)
            return;

        const usuario: Usuario = { ...JSON.parse(salvo), ExigirTrocaSenha: false };
        localStorage.setItem('usuario', JSON.stringify(usuario));
        this.userService.usuario = usuario;
    }

    /** Pede o código de 6 números por e-mail para definir a senha (conta sem senha). */
    SolicitarCodigoDefinirSenha(): Observable<CodigoEnvioResponse> {
        return this.httpClient.post<CodigoEnvioResponse>(environment.Auth.solicitarCodigoDefinirSenha, null);
    }

    /** Define a senha com o código. Não mexe na sessão; depois chame ConcluirDefinicaoSenha(). */
    DefinirSenha(body: DefinirSenhaModel): Observable<ApiResponse> {
        return this.httpClient.post<ApiResponse>(environment.Auth.definirSenha, body, {
            headers: { 'Content-Type': 'application/json' },
        });
    }

    /** Grava TemSenha = true no usuário guardado e no usuario$ (o menu muda sem F5). */
    ConcluirDefinicaoSenha(): void {
        const salvo = localStorage.getItem('usuario');
        if (!salvo)
            return;

        const usuario: Usuario = { ...JSON.parse(salvo), TemSenha: true };
        localStorage.setItem('usuario', JSON.stringify(usuario));
        this.userService.usuario = usuario;
    }

    /**
     * Altera a senha do usuário logado. Em erro 400 o corpo é texto puro (mensagens separadas por \n).
     */
    AlterarSenha(body: { SenhaAtual: string; NovaSenha: string }): Observable<ApiResponse> {
        return this.httpClient.post<ApiResponse>(environment.Auth.alterarSenha, body, {
            headers: { 'Content-Type': 'application/json' },
        });
    }
}
