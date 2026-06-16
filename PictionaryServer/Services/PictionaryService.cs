using Microsoft.AspNetCore.SignalR;
using PictionaryServer.Hubs;
using PictionaryServer.Models;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace PictionaryServer.Services
{
    public class PictionaryService
    {
        private readonly IHubContext<GameHub> hub;
        private static ConcurrentDictionary<string, Partida> Partidas = new();
        public static ConcurrentDictionary<string, Timer> Timers = new();

        public PictionaryService(IHubContext<GameHub> hub)
        {
            this.hub = hub;
        }
        public async Task<Jugador?> ReconectarJugador(string jugadorId, string nuevoConnectionId)
        {
            foreach (var partida in Partidas.Values)
            {
                var jugador = partida.Jugadores.Values.FirstOrDefault(j => j.Id == jugadorId);

                if (jugador != null)
                {
                    jugador.ConnectionId = nuevoConnectionId;
                    if (partida.EstaEnCurso)
                    {
                        var dibujante = partida.Jugadores[partida.DibujanteActualId!];

                        if (jugador.Id == partida.DibujanteActualId)
                            await hub.Clients.Client(jugador.ConnectionId).SendAsync("PalabraAsignada", partida.PalabraActual);

                        if(jugador.EsEspectador)
                            await hub.Clients.Client(jugador.ConnectionId).SendAsync("UnidoComoEspectador", partida.Nombre);

                        await hub.Clients.Client(jugador.ConnectionId).SendAsync("PartidaIniciada", dibujante.Nombre, partida.TiempoRestante);

                        await hub.Clients.Client(jugador.ConnectionId).SendAsync("ActualizarJugadores", ObtenerTopJugadores(partida));

                        foreach (var trazo in partida.TrazosActuales)
                        {
                            await hub.Clients.Client(jugador.ConnectionId).SendAsync("RecibirTrazo", trazo);
                        }

                        return jugador;
                    }
                }
            }

            return null;
        }


        public Partida? CrearPartida(string nombreSala, string nombrejugador, string jugadorId, string idjugador)
        {
            if (string.IsNullOrWhiteSpace(nombreSala))
                return null;
            ExSalirDePartida(jugadorId);

            var partida = new Partida
            {
                Id = Guid.NewGuid().ToString(),
                Nombre = nombreSala,
                EstaEnCurso = false
            };
            var jugador = new Jugador
            {
                Id = jugadorId,
                ConnectionId = idjugador,
                Nombre = nombrejugador,
                PartidaId = partida.Id
            };

            partida.Jugadores.TryAdd(jugador.Id, jugador);
            return Partidas.TryAdd(partida.Id, partida) ? partida : null;
        }

        private static void ExSalirDePartida(string jugadorId)
        {
            foreach (var partidaExistente in Partidas.Values)
            {
                if (partidaExistente.Jugadores.TryRemove(jugadorId, out var jugadorEliminado))
                {
                    if (!partidaExistente.Jugadores.Any())
                    {
                        Partidas.TryRemove(partidaExistente.Id, out var p);
                    }
                    break;
                }
            }
        }

        public async Task<Partida?> UnirseAPartida(string? nombreSala, string nombrejugador, string jugadorId, string idjugador)
        {
            Partida? partida;
            ExSalirDePartida(jugadorId);
            if (string.IsNullOrWhiteSpace(nombreSala))
            {
                partida = Partidas.Values.FirstOrDefault(p => !p.EstaEnCurso) ?? Partidas.Values.FirstOrDefault();
                if (partida == null) return null;
            }
            else
            {
                partida = Partidas.Values.FirstOrDefault(p => p.Nombre.Equals(nombreSala, StringComparison.OrdinalIgnoreCase));
                if (partida == null) return null;
            }
            var jugador = new Jugador
            {
                Id = jugadorId,
                ConnectionId = idjugador,
                Nombre = nombrejugador,
                PartidaId = partida.Id,
                EsEspectador = partida.EstaEnCurso
            };

            if (!partida.Jugadores.TryAdd(jugador.Id, jugador))
                return null;

            if (partida.EstaEnCurso)
            {
                await hub.Clients.Client(jugador.ConnectionId).SendAsync("UnidoComoEspectador", partida.Nombre);

                var dibujante = partida.Jugadores[partida.DibujanteActualId!];

                await hub.Clients.Client(jugador.ConnectionId).SendAsync("PartidaIniciada", dibujante.Nombre, partida.TiempoRestante);

                await hub.Clients.Client(jugador.ConnectionId).SendAsync("ActualizarJugadores", ObtenerTopJugadores(partida));

                foreach (var trazo in partida.TrazosActuales)
                {
                    await hub.Clients.Client(jugador.ConnectionId).SendAsync("RecibirTrazo", trazo);
                }
            }

            return partida;
        }

        private readonly List<string> Palabras =
        [
            "Perro", "Gato", "Casa", "Avión",
            "Computadora", "Pizza", "Dragón",
            "Helado", "Volcán", "Bicicleta",
            "Elefante", "Robot", "Castillo",
            "Tiburón", "Montaña"
        ];

        private readonly Random random = new();
        private string ObtenerPalabra() => Palabras[random.Next(Palabras.Count)];

        public async Task<bool> IniciarPartida(string partidaId)
        {
            if (!Partidas.TryGetValue(partidaId, out var partida) || partida.EstaEnCurso)
                return false;

            var dibujantes = ExObtenerJugadoresNoEspectadores(partida);
            if (dibujantes.Count < 2) return false;

            partida.EstaEnCurso = true;


            partida.DibujanteActualId = dibujantes[0].Id;
            partida.PalabraActual = ObtenerPalabra();
            partida.TiempoRestante = 60;

            await ExNotificarActualizacionJugadores(partida);
            await NotificarInicioTurno(partida);

            var timer = new Timer(async _ => await ActualizarTurno(partida), null, 1000, 1000);
            Timers[partida.Id] = timer;

            return true;
        }

        private async Task NotificarInicioTurno(Partida partida)
        {
            var dibujante = partida.Jugadores[partida.DibujanteActualId!];
            foreach (var jugador in partida.Jugadores.Values)
            {
                await hub.Clients.Client(jugador.ConnectionId).SendAsync("PartidaIniciada", dibujante.Nombre, partida.TiempoRestante);
                if (jugador.Id == partida.DibujanteActualId)
                    await hub.Clients.Client(jugador.ConnectionId).SendAsync("PalabraAsignada", partida.PalabraActual);
            }
        }

        private async Task ActualizarTurno(Partida partida)
        {
            partida.TiempoRestante--;
            foreach (var jugador in partida.Jugadores.Values)
                await hub.Clients.Client(jugador.ConnectionId).SendAsync("TiempoActualizado", partida.TiempoRestante);

            if (partida.TiempoRestante <= 0)
            {
                ExDetenerTimer(partida);
                await ExNotificarTurnoFinalizadoAlDibujante(partida);
                await FinalizarTurno(partida);
            }
        }

        public async Task EnviarTrazo(Partida partida, string dibujanteId, Trazo trazo)
        {

            partida.TrazosActuales.Add(trazo);

            foreach (var jugador in partida.Jugadores.Values)
            {
                if (jugador.Id != dibujanteId)
                    await hub.Clients.Client(jugador.ConnectionId).SendAsync("RecibirTrazo", trazo);
            }
        }

        public List<JugadorPuntuacionDTO> ObtenerTopJugadores(Partida partida)
        {
            return partida.Jugadores.Values.Where(x => !x.EsEspectador)
                .OrderByDescending(x => x.Puntaje).Take(3)
                .Select(x => new JugadorPuntuacionDTO { Nombre = x.Nombre, Puntos = x.Puntaje }).ToList();
        }

        public async Task EnviarRespuesta(Partida partida, string jugadorId, string respuesta)
        {
            if (!partida.Jugadores.TryGetValue(jugadorId, out var jugador)) return;

            foreach (var participante in partida.Jugadores.Values)
                await hub.Clients.Client(participante.ConnectionId).SendAsync("MensajeRecibido", jugador.Nombre, respuesta);

            if (NormalizarTexto(respuesta) == NormalizarTexto(partida.PalabraActual!))
            {
                await PalabraAdivinada(partida, jugador);
            }
        }

        private async Task PalabraAdivinada(Partida partida, Jugador adivinador)
        {
            if (partida.DibujanteActualId == null || !partida.Jugadores.TryGetValue(partida.DibujanteActualId, out var dibujante))
                return;

            adivinador.Puntaje += 100;
            dibujante.Puntaje += 50;

            ExDetenerTimer(partida);
            await ExNotificarTurnoFinalizadoAlDibujante(partida);

            await ExNotificarActualizacionJugadores(partida);
            foreach (var jugador in partida.Jugadores.Values)
                await hub.Clients.Client(jugador.ConnectionId).SendAsync("PalabraAdivinada", partida.PalabraActual, adivinador.Nombre);

            await ExPausarYLimpiarCanvas(partida);

            // Verificar si alguien ganó
            if (adivinador.Puntaje >= 500 || dibujante.Puntaje >= 500)
            {
                var resultados = partida.Jugadores.Values
                    .Where(x => !x.EsEspectador)
                    .OrderByDescending(x => x.Puntaje)
                    .Select(x => new JugadorPuntuacionDTO { Nombre = x.Nombre, Puntos = x.Puntaje })
                    .ToList();
                foreach (var jugador in partida.Jugadores.Values)
                    await hub.Clients.Client(jugador.ConnectionId).SendAsync("PartidaFinalizada", resultados);

                await ReiniciarPartida(partida);

                return;
            }

            // Seleccionar nuevo dibujante y empezar siguiente turno
            var nuevoDibujante = ExSeleccionarNuevoDibujante(partida, partida.DibujanteActualId!);
            if (nuevoDibujante != null)
                await ExConfigurarNuevoTurno(partida, nuevoDibujante);
        }

        public async Task LimpiarCanvas(Partida partida)
        {
            partida.TrazosActuales.Clear();

            foreach (var jugador in partida.Jugadores.Values)
                await hub.Clients.Client(jugador.ConnectionId).SendAsync("CanvasLimpiado");
        }

        private async Task FinalizarTurno(Partida partida)
        {
            foreach (var jugador in partida.Jugadores.Values)
                await hub.Clients.Client(jugador.ConnectionId).SendAsync("MostrarPalabra", partida.PalabraActual);

            await ExPausarYLimpiarCanvas(partida);

            var nuevoDibujante = ExSeleccionarNuevoDibujante(partida, partida.DibujanteActualId!);
            if (nuevoDibujante != null)
                await ExConfigurarNuevoTurno(partida, nuevoDibujante);
        }

        public Partida? ObtenerPartida(string idJugador)
        {
            return Partidas.Values.FirstOrDefault(p => p.Jugadores.ContainsKey(idJugador));
        }

        private async Task ReiniciarPartida(Partida partida)
        {
            partida.EstaEnCurso = false;
            partida.DibujanteActualId = null;
            partida.PalabraActual = null;
            partida.TiempoRestante = 0;

            foreach (var jugador in partida.Jugadores.Values)
            {
                jugador.EsEspectador = false;
                jugador.Puntaje = 0;
            }

            await Task.Delay(5000);

            foreach (var jugador in partida.Jugadores.Values)
                await hub.Clients.Client(jugador.ConnectionId).SendAsync("PartidaReiniciada");


        }

        // Metodos Extraidos que se utilizan mas de una vez para evitar duplicacion de codigo y mejorar la legibilidad

        private List<Jugador> ExObtenerJugadoresNoEspectadores(Partida partida)
        {
            return partida.Jugadores.Values.Where(x => !x.EsEspectador).ToList();
        }

        private async Task ExNotificarActualizacionJugadores(Partida partida)
        {
            var top = ObtenerTopJugadores(partida);
            foreach (var jugador in partida.Jugadores.Values)
                await hub.Clients.Client(jugador.ConnectionId).SendAsync("ActualizarJugadores", top);
        }

        private void ExDetenerTimer(Partida partida)
        {
            if (Timers.TryGetValue(partida.Id, out var timer))
            {
                timer.Dispose();
                Timers.TryRemove(partida.Id, out _);
            }
        }

        private async Task ExNotificarTurnoFinalizadoAlDibujante(Partida partida)
        {
            if (partida.DibujanteActualId != null && partida.Jugadores.TryGetValue(partida.DibujanteActualId, out var dibujante))
                await hub.Clients.Client(dibujante.ConnectionId).SendAsync("TurnoFinalizado");
        }

        private async Task ExPausarYLimpiarCanvas(Partida partida)
        {
            await Task.Delay(3000);
            await LimpiarCanvas(partida);
        }

        private Jugador? ExSeleccionarNuevoDibujante(Partida partida, string dibujanteAnterior)
        {
            var jugadores = ExObtenerJugadoresNoEspectadores(partida);
            if (jugadores.Count == 0) return null;
            
            //if (jugadores.Count == 1) return jugadores[0];

            Jugador nuevo;
            do
            {
                nuevo = jugadores[random.Next(jugadores.Count)];
            } while (nuevo.Id == dibujanteAnterior);
            return nuevo;
        }

        private async Task ExConfigurarNuevoTurno(Partida partida, Jugador nuevoDibujante)
        {
            partida.DibujanteActualId = nuevoDibujante.Id;
            partida.PalabraActual = ObtenerPalabra();
            partida.TiempoRestante = 60;

            await NotificarInicioTurno(partida);

            var timer = new Timer(async _ => await ActualizarTurno(partida), null, 1000, 1000);
            Timers[partida.Id] = timer;
        }

        private string NormalizarTexto(string texto)
        {
            texto = texto.Trim();

            while (texto.Contains("  "))
                texto = texto.Replace("  ", " ");

            var normalized =
                texto.Normalize(NormalizationForm.FormD);

            var sb = new StringBuilder();

            foreach (char c in normalized)
            {
                var category =
                    CharUnicodeInfo.GetUnicodeCategory(c);

                if (category != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }

            return sb.ToString()
                .Normalize(NormalizationForm.FormC)
                .ToUpperInvariant();
        }
    }
}