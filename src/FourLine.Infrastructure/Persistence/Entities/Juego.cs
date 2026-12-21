using System;
using System.Collections.Generic;

namespace FourLine.Infrastructure.Persistence.Entities;

public partial class Juego
{
    public int IdJuego { get; set; }

    public string Tipo { get; set; } = null!;

    public short CantidadJugadores { get; set; }

    public virtual ICollection<Partidum> Partida { get; set; } = new List<Partidum>();
}
