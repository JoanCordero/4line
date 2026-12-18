using System;
using System.Collections.Generic;

namespace FourLine.Infrastructure.Persistence.Entities;

public partial class Resultado
{
    public Guid IdResultado { get; set; }

    public Guid IdPartida { get; set; }

    public Guid IdSesion { get; set; }

    public Guid IdParticipante { get; set; }

    public string Resultado1 { get; set; } = null!;

    public virtual Participante Participante { get; set; } = null!;

    public virtual Partidum Partidum { get; set; } = null!;
}
