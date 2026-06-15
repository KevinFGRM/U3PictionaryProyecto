using Microsoft.AspNetCore.SignalR;
using PictionaryServer.Models;
using PictionaryServer.Services;

namespace PictionaryServer.Hubs
{
    public class GameHub : Hub
    {
        private readonly PictionaryService pictionaryService;

        public GameHub(PictionaryService pictionaryService)
        {
            this.pictionaryService = pictionaryService;
        }
        public async Task Reconectar(string jugadorId)
        {
            var jugador = await pictionaryService.ReconectarJugador(jugadorId, Context.ConnectionId);

            if (jugador == null)
                return;

            await Clients.Caller.SendAsync("Reconectado");
        }


        public async Task CrearPartida(string nombreSala, string nombreJugador, string jugadorId)
        {
            var partida = pictionaryService.CrearPartida(nombreSala, nombreJugador, jugadorId, Context.ConnectionId);

            if (partida == null)
            {
                await Clients.Caller.SendAsync("Error", "No fue posible crear la partida.");
                return;
            }
            if (partida.Jugadores.Count == 0)
            {
                await Clients.Caller.SendAsync("Error", "No fue posible crear la partida.");
                return;
            }
            await Clients.Caller.SendAsync("PartidaCreada", partida);
        }

        public async Task UnirseAPartida(string? nombreSala, string nombreJugador, string jugadorId)
        {
            var partida = await pictionaryService.UnirseAPartida(nombreSala, nombreJugador, jugadorId, Context.ConnectionId);

            if (partida == null)
            {
                await Clients.Caller.SendAsync("Error", "No fue posible unirse a la partida.");
                return;
            }

            await Clients.Caller.SendAsync("PartidaUnida", partida);

            foreach (var jugador in partida.Jugadores.Values)
            {
                if (jugador.ConnectionId != Context.ConnectionId)
                {
                    await Clients.Client(jugador.ConnectionId).SendAsync("JugadorUnido", nombreJugador);
                }
            }
        }
        public async Task IniciarPartida(string jugadorId)
        {
            var partida = pictionaryService.ObtenerPartida(jugadorId);

            if (partida == null)
            {
                await Clients.Caller.SendAsync("Error", "No perteneces a ninguna partida.");
                return;
            }

            var resultado = await pictionaryService.IniciarPartida(partida.Id);

            if (!resultado)
            {
                await Clients.Caller.SendAsync("Error", "No fue posible iniciar la partida.");
            }

            //await Clients.Caller.SendAsync("PartidaIniciada", "La partida ha comenzado.");
        }

        public async Task EnviarTrazo(Trazo trazo, string jugadorId)
        {
            var partida = pictionaryService.ObtenerPartida(jugadorId);

            if (partida == null)
                return;

            await pictionaryService.EnviarTrazo(partida, jugadorId, trazo);
        }
        public async Task LimpiarCanvas()
        {
            var partida = pictionaryService.ObtenerPartida(Context.ConnectionId);

            if (partida == null)
                return;

            await pictionaryService.LimpiarCanvas(
                partida);
        }

        public async Task EnviarRespuesta(string respuesta, string jugadorId)
        {
            var partida =
                pictionaryService.ObtenerPartida(
                    jugadorId);

            if (partida == null)
                return;

            await pictionaryService.EnviarRespuesta(
                partida,
                jugadorId,
                respuesta);
        }
    }
}