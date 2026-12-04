using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Models.Eventos;

/// <summary>Body do <c>PUT Evento/AtualizarStatus?id=</c>: troca só o status do evento (menu do status nos cartões da Agenda).</summary>
public class EventoStatusModel
{
    public StatusEvento EVE_STATUS { get; set; }
}
