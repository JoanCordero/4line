using System;
using System.Collections.Generic;

namespace FourLine.Infrastructure.Persistence.Entities;

public partial class Jugadum
{
    public Guid IdJugada { get; set; }

    public Guid IdAccion { get; set; }

    public Guid IdPartida { get; set; }

    public Guid IdSesion { get; set; }

    public Guid IdParticipante { get; set; }

    public int NumeroJugada { get; set; }

    public string Accion { get; set; } = null!;

    public DateTime FechaJugada { get; set; }

    public virtual Participante Participante { get; set; } = null!;

    public virtual Partidum Partidum { get; set; } = null!;
}
