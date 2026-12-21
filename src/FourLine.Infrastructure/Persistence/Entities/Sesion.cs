using System;
using System.Collections.Generic;

namespace FourLine.Infrastructure.Persistence.Entities;

public partial class Sesion
{
    public Guid IdSesion { get; set; }

    public string CodSesion { get; set; } = null!;

    public DateTime FechaCreacion { get; set; }

    public string Estado { get; set; } = null!;

    public virtual ICollection<Participante> Participantes { get; set; } = new List<Participante>();

    public virtual ICollection<Partidum> Partida { get; set; } = new List<Partidum>();
}
