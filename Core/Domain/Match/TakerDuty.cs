namespace Football.Core.Domain
{
    /// <summary>Pelotas paradas en las que el DT elige quién patea. El orden no se cambia: queda guardado en las partidas.</summary>
    public enum TakerDuty
    {
        /// <summary>Penales (del partido y de la tanda).</summary>
        Penalties,
        /// <summary>Tiros libres cerca del área: al arco o para el centro.</summary>
        FreeKicks,
        /// <summary>Córners.</summary>
        Corners
    }
}
