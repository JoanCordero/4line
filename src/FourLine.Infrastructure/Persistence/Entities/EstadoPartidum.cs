using System;
using System.Collections.Generic;

namespace FourLine.Infrastructure.Persistence.Entities;

public partial class EstadoPartidum
{
    public Guid IdPartida { get; set; }

    public Guid IdSesion { get; set; }

    public Guid? IdParticipanteTurno { get; set; }

    public string Tablero { get; set; } = null!;

    public int Version { get; set; }

    public DateTime FechaActualizacion { get; set; }

    public virtual Participante? Participante { get; set; }

    public virtual Partidum Partidum { get; set; } = null!;
}
