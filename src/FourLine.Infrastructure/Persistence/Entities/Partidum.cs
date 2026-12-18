using System;
using System.Collections.Generic;

namespace FourLine.Infrastructure.Persistence.Entities;

public partial class Partidum
{
    public Guid IdPartida { get; set; }

    public int IdJuego { get; set; }

    public Guid IdSesion { get; set; }

    public int NumeroPartida { get; set; }

    public DateTime? FechaInicio { get; set; }

    public DateTime? FechaFin { get; set; }

    public string Estado { get; set; } = null!;

    public string Configuracion { get; set; } = null!;

    public virtual ICollection<EstadoPartidum> EstadoPartida { get; set; } = new List<EstadoPartidum>();

    public virtual Juego IdJuegoNavigation { get; set; } = null!;

    public virtual Sesion IdSesionNavigation { get; set; } = null!;

    public virtual ICollection<Jugadum> Jugada { get; set; } = new List<Jugadum>();

    public virtual ICollection<Resultado> Resultados { get; set; } = new List<Resultado>();
}
