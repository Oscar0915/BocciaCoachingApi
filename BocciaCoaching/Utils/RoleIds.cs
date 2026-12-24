namespace BocciaCoaching.Utils
{
    /// <summary>
    /// ES: Identificadores fijos (GUID) de los roles del sistema.
    /// Reemplazan los antiguos IDs enteros (1=Admin, 2=Coach, 3=Atleta).
    /// Se siembran en la base de datos mediante HasData en ApplicationDbContext.
    /// EN: Well-known role GUIDs. They replace the old integer role ids.
    /// </summary>
    public static class RoleIds
    {
        public static readonly Guid Admin = new("00000000-0000-0000-0000-000000000001");
        public static readonly Guid Coach = new("00000000-0000-0000-0000-000000000002");
        public static readonly Guid Athlete = new("00000000-0000-0000-0000-000000000003");

        /// <summary>ES: Atiende PQRS y tickets en el back office (no administra usuarios).</summary>
        public static readonly Guid Support = new("00000000-0000-0000-0000-000000000004");

        /// <summary>ES: Revisa las publicaciones de la comunidad en el back office (que respeten el deporte y no estén fuera de contexto).</summary>
        public static readonly Guid Moderator = new("00000000-0000-0000-0000-000000000005");

        /// <summary>ES: Administrador de una entidad (federación, liga, club).</summary>
        public static readonly Guid Entity = new("00000000-0000-0000-0000-000000000006");

        /// <summary>ES: Profesional del equipo biomédico de una entidad (fisioterapeuta, médico, preparador físico, psicólogo).</summary>
        public static readonly Guid Biomedical = new("00000000-0000-0000-0000-000000000007");
    }
}

