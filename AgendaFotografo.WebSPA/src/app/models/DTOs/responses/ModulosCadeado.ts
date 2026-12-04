/* eslint-disable @typescript-eslint/naming-convention */
// GET UpgradePlano/Modulos (só a role Fotografo, plano 27): módulos que a conta Gratuito vê no menu com cadeado.
// Fora do Gratuito vem PlanoNome nulo e a lista vazia. Os números são os do enum ModuloPlano, em ordem.
export class ModulosCadeado {
    PlanoNome: string | null;
    ModulosComCadeado: number[];
}
