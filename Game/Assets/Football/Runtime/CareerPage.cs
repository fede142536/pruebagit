using System;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Secciones de la partida de carrera (barra de abajo y subpantallas).</summary>
    public enum CareerSection
    {
        /// <summary>Central: próximo partido, calendario, tabla y buzón.</summary>
        Hub,
        /// <summary>Plantilla y táctica.</summary>
        Squad,
        /// <summary>Mercado y ojeo.</summary>
        Market,
        /// <summary>Oficina y objetivos.</summary>
        Office,
        /// <summary>Finanzas y entradas.</summary>
        Finance,
        /// <summary>Remodelación del estadio (se abre desde Finanzas).</summary>
        Stadium,
        /// <summary>Once inicial y banco (se abre desde Plantilla).</summary>
        Lineup,
        /// <summary>Calendario de todos los partidos del club, jugados y por jugar (se abre desde la Central).</summary>
        Calendar,
        /// <summary>Historial de las competiciones jugadas (se abre desde la Central).</summary>
        History,
        /// <summary>Contratos del plantel y renovaciones (se abre desde Plantilla).</summary>
        Contracts,
        /// <summary>Transferibles, ofertas, cesiones y recompras (se abre desde Mercado).</summary>
        Transfers,
        /// <summary>Reserva y juveniles (se abre desde Plantilla).</summary>
        Reserve,
        /// <summary>Elección del sponsor de la temporada.</summary>
        Sponsor,
        /// <summary>Tabla de posiciones completa, con zonas de copa y goleadores (se abre desde la Central).</summary>
        Standings,
        /// <summary>Entrenamiento del plantel: enfoque, intensidad e individuales (se abre desde el menú del plantel).</summary>
        Training,
        /// <summary>Ofertas de trabajo de otros clubes (tras una buena temporada o un despido).</summary>
        JobOffers,
        /// <summary>Informes del cuerpo técnico: del rival y del último partido (se abren desde la Central).</summary>
        Reports,
        /// <summary>Cuerpo médico: estado físico, carga y riesgo de lesión (se abre desde el menú del plantel).</summary>
        Medical,
        /// <summary>Vestuario: personalidades, grupitos y mentoría (se abre desde el menú del plantel).</summary>
        Dressing,
        /// <summary>Precontratos y representantes (se abre desde el menú de mercado).</summary>
        Agents,
        /// <summary>Lista de ojeo y objetivos de fichaje (se abre desde el menú de mercado).</summary>
        Shortlist,
        /// <summary>Consejos del asistente técnico (se abre desde el menú del plantel).</summary>
        Assistant,
        /// <summary>Estadísticas de los jugadores y del equipo (se abre desde la central y desde el menú del plantel).</summary>
        PlayerStats,
        /// <summary>Proyectos plurianuales del club (se abre desde el menú de oficina).</summary>
        Projects,
        /// <summary>Todas las obras en marcha del club: estadio, instalaciones y proyecto (se abre desde el menú de oficina, el estadio y los proyectos).</summary>
        Works,
        /// <summary>Resumen de cada temporada terminada (se abre solo al terminar y desde el menú de temporada).</summary>
        Recap,
        /// <summary>Reclutamiento de juveniles: reclutadores, informes y pedidos de salida (se abre desde el menú del plantel).</summary>
        Recruiting,
        /// <summary>Menú de baldosas de una pestaña de la barra (plantilla, traspasos, oficina o temporada).</summary>
        Menu,
        /// <summary>Dificultad, duración y velocidad de los partidos de la carrera (se abre desde el menú de oficina y desde la pantalla previa al partido).</summary>
        MatchOptions,
        /// <summary>Qué avisos del buzón se quieren recibir (se abre desde la oficina).</summary>
        Notifications,
        /// <summary>Buzón completo: asuntos por resolver y todas las noticias (se abre desde la central).</summary>
        Inbox,
        /// <summary>Historial de los mercados de fichajes, ventana por ventana (se abre desde el menú de mercado).</summary>
        TransferLog,
        /// <summary>Ligas de otros países.</summary>
        WorldLeagues,
        /// <summary>Pretemporada: vacaciones, preparación, torneos de verano y amistosos (se abre desde el menú de temporada).</summary>
        PreSeason,
        /// <summary>Negociación de un pase: con el club y con el jugador (se abre desde el mercado y la lista de ojeo).</summary>
        Deal,
        /// <summary>La previa del próximo partido: árbitro, VAR, cancha y viaje (se abre desde la central y desde el menú de temporada).</summary>
        Matchday,
        /// <summary>Cuerpo técnico: puestos, candidatos, cursos y despidos (se abre desde el menú del plantel).</summary>
        Staff,
        /// <summary>El contrato del DT: propuesta, oferta de otro club, renovación o el vigente (se abre al empezar, desde la oficina y desde el mercado de técnicos).</summary>
        CoachContract
    }

    /// <summary>Lo que una pantalla de carrera necesita del contenedor: la partida, la línea de estado y la navegación.</summary>
    public interface ICareerHost
    {
        /// <summary>Partida en curso (null antes de empezar).</summary>
        CareerSession Session { get; }

        /// <summary>Mensaje en la línea de estado.</summary>
        void SetStatus(string text);

        /// <summary>Pide una acción al controlador (jugar, empezar, cargar, salir).</summary>
        void Request(CareerAction action);

        /// <summary>Ajustes generales del juego.</summary>
        GameSettings Settings { get; }

        /// <summary>El partido de hoy quedó a medias: se sigue, no se empieza.</summary>
        System.Func<bool> HalfPlayed { get; }

        /// <summary>Elige una ranura de partida y pide una acción sobre ella (continuar, crear una nueva o borrar).</summary>
        void SelectSlot(int slot, CareerAction action);

        /// <summary>Abre otra sección.</summary>
        void Open(CareerSection section);

        /// <summary>Abre los informes del cuerpo técnico en una solapa (0 = rival, 1 = último partido).</summary>
        void OpenReports(int tab);

        /// <summary>Texto de una noticia del buzón, con los nombres ya resueltos.</summary>
        string NewsText(NewsItem item);

        /// <summary>Entrada (punteros, teclado y texto escrito).</summary>
        PointerInput Input { get; }

        /// <summary>Muestra el popup que corresponda (contrato rescindido o evento inesperado) si hay uno pendiente.</summary>
        void CheckPopups();

        /// <summary>Hay un popup abierto (evento o rescisión): el avance automático de días espera.</summary>
        bool PopupVisible { get; }

        /// <summary>Abre la pantalla donde se resuelve un asunto (o su pregunta) y recuerda a dónde volver.</summary>
        void OpenMatter(Matter matter, CareerSection back);

        /// <summary>Abre el estadio en una categoría de obra y recuerda a dónde volver.</summary>
        void OpenStadium(Football.Core.Management.RemodelCategory category, CareerSection back);

        /// <summary>Abre las instalaciones del club (en Finanzas) y recuerda a dónde volver.</summary>
        void OpenFacilities(CareerSection back);

        /// <summary>Muestra la ficha de un jugador encima de la pantalla abierta.</summary>
        /// <param name="playerId">Jugador (tiene que existir en la partida).</param>
        void ShowPlayerCard(int playerId);

        /// <summary>Pregunta si se rescinde el contrato de un jugador del club, con lo que cuesta y a quién le cae mal.</summary>
        void AskRelease(int playerId);

        /// <summary>Abre el mercado con un jugador elegido, para ojearlo u ofertar por él.</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="back">A dónde volver.</param>
        void OpenMarketPlayer(int playerId, CareerSection back);

        /// <summary>Abre la negociación con un jugador de otro club o libre.</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="back">A dónde volver.</param>
        void OpenDeal(int playerId, CareerSection back);

        /// <summary>Abre la hoja de un contrato para leerlo y firmarlo.</summary>
        /// <param name="clubId">Club que hizo una oferta, o 0 para el propio.</param>
        /// <param name="back">A dónde volver.</param>
        void OpenCoachContract(int clubId, CareerSection back);

        /// <summary>Avisa, encima de la pantalla abierta, que el cupo de extranjeros está completo.</summary>
        void AlertForeignQuota();

        /// <summary>Abre el mercado con los jugadores de un club.</summary>
        /// <param name="clubId">Club.</param>
        /// <param name="back">A dónde volver.</param>
        void OpenMarketClub(int clubId, CareerSection back);

        /// <summary>Marca leída una noticia y abre la pantalla donde se amplía.</summary>
        void OpenNews(NewsItem item, CareerSection back);

        /// <summary>Camiseta elegida para el próximo partido: 0 titular (primera equipación), 1 alternativa (segunda).</summary>
        int KitChoice { get; set; }

        /// <summary>Camiseta del rival para el próximo partido: 0 titular, 1 alternativa.</summary>
        int RivalKitChoice { get; set; }

        /// <summary>Abre una sección y recuerda a cuál volver cuando se salga de ella (por ejemplo, de la alineación a la pantalla previa al partido).</summary>
        void OpenFrom(CareerSection section, CareerSection back);

        /// <summary>Abre la alineación para el partido que se está por jugar: lo que se cambie vale solo para ese partido.</summary>
        void OpenMatchLineup(CareerSection back);

        /// <summary>A qué sección volver: la que se recordó con <see cref="OpenFrom"/> (una sola vez) o la indicada por defecto.</summary>
        CareerSection TakeBack(CareerSection fallback);
    }

    /// <summary>
    /// Base de cada pantalla de la carrera: un grupo propio dentro del lienzo del contenedor, que se arma una vez y solo
    /// cambia textos al refrescar (nada se crea por fotograma). Sin lógica de juego: lee y pide todo a <see cref="CareerSession"/>.
    /// </summary>
    public abstract class CareerPage
    {
        /// <summary>Raíz de la pantalla.</summary>
        protected readonly Transform Panel;
        /// <summary>Contenedor.</summary>
        protected readonly ICareerHost Host;

        /// <summary>Crea el grupo (oculto).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="name">Nombre del grupo.</param>
        /// <param name="host">Contenedor.</param>
        protected CareerPage(Transform root, string name, ICareerHost host)
        {
            Host = host;
            Panel = CreateGroup(root, name);
            Panel.gameObject.SetActive(false);
        }

        /// <summary>Partida.</summary>
        protected CareerSession Session => Host.Session;

        /// <summary>Datos de la partida.</summary>
        protected CareerData Data => Host.Session.Data;

        /// <summary>Está a la vista.</summary>
        public bool Visible => Panel.gameObject.activeSelf;

        /// <summary>Muestra u oculta la pantalla (al mostrarla, la refresca).</summary>
        public virtual void SetVisible(bool visible)
        {
            Panel.gameObject.SetActive(visible);
            if (visible)
            {
                Refresh();
            }
        }

        /// <summary>Vuelve a escribir los textos con el estado actual.</summary>
        public abstract void Refresh();

        /// <summary>Procesa un toque (coordenadas del área de diseño).</summary>
        public abstract void Tap(Vector2 p);

        /// <summary>Trabajo por fotograma (animaciones o teclado); por defecto nada.</summary>
        public virtual void Tick(float deltaTime)
        {
        }

        /// <summary>Crea un grupo vacío del tamaño del área de diseño.</summary>
        public static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = UiKit.Reference;
            return go.transform;
        }

        /// <summary>Definición del archivo de equipos para un club (escudo y camisetas), o una mínima si no está.</summary>
        public static TeamDefinition TeamOf(Club club)
        {
            TeamDefinition found = Array.Find(TeamCatalog.AllTeams, t => t.Name == club.Name);
            return found ?? ForeignKits.TeamFor(club.Name, club.ShortName);
        }

        /// <summary>Nombre de un club para una columna angosta: el completo si entra; si no, el común («Gimnasia LP»), nunca cortado con puntos suspensivos.</summary>
        /// <param name="club">Club.</param>
        /// <param name="max">Letras que entran.</param>
        public static string ClubLabel(Club club, int max) => club.Name.Length <= max ? club.Name : TeamOf(club).CardName;

        /// <summary>Camisetas de relleno para los clubes extranjeros de las copas (el archivo de equipos solo tiene los argentinos): colores estables sacados del nombre.</summary>
        public static class ForeignKits
        {
            /// <summary>Equipo con camiseta titular de color propio y alternativa blanca (o celeste si el titular ya es claro).</summary>
            /// <param name="name">Nombre del club.</param>
            /// <param name="shortName">Sigla.</param>
            public static TeamDefinition TeamFor(string name, string shortName)
            {
                int hash = 17;
                foreach (char c in name ?? string.Empty)
                {
                    hash = hash * 31 + c;
                }

                float hue = (hash & 0x7fffffff) % 360 / 360f;
                Color main = Color.HSVToRGB(hue, 0.75f, 0.7f);
                string shirt = "#" + ColorUtility.ToHtmlStringRGB(main);
                bool stripes = ((hash >> 8) & 1) == 0;
                return new TeamDefinition
                {
                    Name = name, ShortName = shortName,
                    Home = new KitDefinition { Shirt = shirt, Secondary = "#FFFFFF", Pattern = stripes ? "Stripes" : "Solid", Shorts = "#FFFFFF", Socks = shirt },
                    Away = new KitDefinition { Shirt = "#F2F2F2", Secondary = shirt, Pattern = stripes ? "Band" : "Solid", Shorts = shirt, Socks = "#F2F2F2" }
                };
            }
        }

        /// <summary>Media del club en el catálogo (para las estrellas), o 0 si no está.</summary>
        public static float RatingOf(Club club)
        {
            int i = Array.FindIndex(TeamCatalog.AllTeams, t => t.Name == club.Name);
            return i >= 0 ? TeamCatalog.RatingAll(i) : 0f;
        }
    }
}
