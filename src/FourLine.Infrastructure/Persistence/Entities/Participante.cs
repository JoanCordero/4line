using System;
using System.Collections.Generic;

namespace FourLine.Infrastructure.Persistence.Entities;

public partial class Participante
{
    public Guid IdParticipante { get; set; }

    public Guid IdJugador { get; set; }

    public Guid IdSesion { get; set; }

    public short Posicion { get; set; }

    public bool Confirmado { get; set; }

    public virtual ICollection<EstadoPartidum> EstadoPartida { get; set; } = new List<EstadoPartidum>();

    public virtual Jugador IdJugadorNavigation { get; set; } = null!;

    public virtual Sesion IdSesionNavigation { get; set; } = null!;

    public virtual ICollection<Jugadum> Jugada { get; set; } = new List<Jugadum>();

    public virtual ICollection<Resultado> Resultados { get; set; } = new List<Resultado>();
}
