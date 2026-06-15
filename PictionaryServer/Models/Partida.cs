using System.Collections.Concurrent;

namespace PictionaryServer.Models
{
    public class Partida
    {
        public string Id { get; set; } = null!;
        public string Nombre { get; set; } = null!;
        public ConcurrentDictionary<string, Jugador> Jugadores { get; set; } = new();
        public string? DibujanteActualId { get; set; }
        public string? PalabraActual { get; set; }
        public bool EstaEnCurso { get; set; } = false;
        public int TiempoRestante { get; set; }

        public List<Trazo> TrazosActuales { get; set; } = [];
    }
    public class Jugador
    {
        public string Id { get; set; } = null!; // UUID para reconeccion
        public string ConnectionId { get; set; } = null!;
        public string Nombre { get; set; } = null!;
        public int Puntaje { get; set; } = 0;
        public bool EsDibujante { get; set; } = false;
        public bool EsEspectador { get; set; } = false;
        public string PartidaId { get; set; } = null!;
    }
    public class Trazo
    {
        // con Points se descuadraban los trazos, por eso se cambio a Puntos decimales
        public List<PuntoDibujo> Puntos { get; set; } = [];
        public string Color { get; set; } = "#000000";
        public int Grosor { get; set; } = 4;
        public bool EsBorrador { get; set; }
    }
    public class PuntoDibujo
    {
        public double X { get; set; }
        public double Y { get; set; }
    }
}
