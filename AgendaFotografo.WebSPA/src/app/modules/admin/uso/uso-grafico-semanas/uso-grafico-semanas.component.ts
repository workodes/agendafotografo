import { NgIf } from '@angular/common';
import { ChangeDetectionStrategy, Component, Input } from '@angular/core';
import { AtividadeSemana } from 'app/models/DTOs/responses/AtividadeResumo';
import { formatarDiaMes } from 'app/utils/data-evento';
import { chartBase, COR_SECUNDARIA_GRAFICO, COR_TEXTO_GRAFICO, corPrincipalGrafico } from 'app/utils/grafico';
import { NgApexchartsModule } from 'ng-apexcharts';

// Gráfico do Uso das contas (plano 29): contas distintas com alguma ação em cada uma das 8 semanas, por tipo de conta (barras agrupadas).
@Component({
    selector: 'app-uso-grafico-semanas',
    standalone: true,
    imports: [NgIf, NgApexchartsModule],
    templateUrl: './uso-grafico-semanas.component.html',
    changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UsoGraficoSemanasComponent {
    @Input() set semanas(valor: AtividadeSemana[] | null | undefined) {
        this._montar(valor ?? []);
    }

    vazio = true;
    descricao = '';

    series: any[] = [];
    chart: any = chartBase(260);
    colors: string[] = [];
    plotOptions: any = { bar: { columnWidth: '70%', borderRadius: 2 } };
    dataLabels: any = { enabled: false };
    xaxis: any = {
        categories: [],
        labels: { style: { colors: COR_SECUNDARIA_GRAFICO, fontSize: '12px' }, rotate: 0, hideOverlappingLabels: true },
        axisBorder: { show: false },
        axisTicks: { show: false },
    };
    yaxis: any = {
        min: 0,
        forceNiceScale: true,
        decimalsInFloat: 0,
        labels: { style: { colors: COR_SECUNDARIA_GRAFICO, fontSize: '12px' }, formatter: (v: number) => String(Math.round(v)) },
    };
    grid: any = { borderColor: '#F0E2D6', strokeDashArray: 3, padding: { left: 4, right: 4 } };
    legend: any = { position: 'top', horizontalAlign: 'left', fontSize: '12px', labels: { colors: COR_TEXTO_GRAFICO } };
    tooltip: any = { y: { formatter: (v: number) => `${v} ${v === 1 ? 'conta' : 'contas'}` } };
    stroke: any = { show: true, width: 1, colors: ['transparent'] };
    responsive: any[] = [{ breakpoint: 600, options: { chart: { height: 240 }, xaxis: { labels: { rotate: -45, style: { fontSize: '11px' } } } } }];

    private _montar(semanas: AtividadeSemana[]): void {
        const categorias = semanas.map(s => formatarDiaMes(s.Inicio));
        const coord = semanas.map(s => s.Coordenadores);
        const pagos = semanas.map(s => s.FotografosPagos);
        const gratis = semanas.map(s => s.Gratuitos);
        this.vazio = [...coord, ...pagos, ...gratis].every(n => n === 0);
        this.series = [
            { name: 'Coordenadores', data: coord },
            { name: 'Fotógrafos pagos', data: pagos },
            { name: 'Gratuitos', data: gratis },
        ];
        // Marrom do apoio (#7C2D12), laranja da marca (só preenchimento, sem texto) e stone-400.
        this.colors = ['#7C2D12', corPrincipalGrafico(), '#A8A29E'];
        this.xaxis = { ...this.xaxis, categories: categorias };
        const parte = (nome: string, nums: number[]) => `${nome}: ${categorias.map((c, i) => `semana de ${c} ${nums[i]}`).join(', ')}`;
        this.descricao = `Contas com alguma ação por semana, nas últimas ${semanas.length} semanas. ${parte('Coordenadores', coord)}. ${parte('Fotógrafos pagos', pagos)}. ${parte('Gratuitos', gratis)}.`;
    }
}
