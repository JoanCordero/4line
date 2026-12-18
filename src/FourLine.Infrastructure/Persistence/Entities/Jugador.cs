using System;
using System.Collections.Generic;

namespace FourLine.Infrastructure.Persistence.Entities;

public partial class Jugador
{
    public Guid IdJugador { get; set; }

    public string NombreUsuario { get; set; } = null!;

    public DateTime FechaRegistro { get; set; }

    public virtual ICollection<Participante> Participantes { get; set; } = new List<Participante>();
}
