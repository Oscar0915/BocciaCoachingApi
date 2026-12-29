using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BocciaCoaching.Models.Entities
{
    /// <summary>
    /// ES: Publicación del feed de la comunidad: texto y hasta 4 imágenes. El alcance decide quién la ve
    /// (global, nacional, regional, un equipo o solo seguidores). El país y la región se copian del autor
    /// al publicar, para que cambiar el perfil no mueva publicaciones viejas.
    /// </summary>
    [Table("FeedPost")]
    public class FeedPost
    {
        [Key]
        public Guid FeedPostId { get; set; }

        public Guid AuthorId { get; set; }

        [MaxLength(4000)]
        public string Text { get; set; } = string.Empty;

        /// <summary>ES: global | national | regional | team | followers.</summary>
        [MaxLength(12)]
        public string Audience { get; set; } = FeedAudiences.Followers;

        [MaxLength(8)]
        public string? CountryCode { get; set; }

        [MaxLength(12)]
        public string? SubdivisionCode { get; set; }

        /// <summary>ES: Equipo cuando el alcance es "team".</summary>
        public Guid? TeamId { get; set; }

        public int ReactionCount { get; set; }
        public int CommentCount { get; set; }
        public int ReportCount { get; set; }

        /// <summary>ES: Oculta por moderación (solo la ven su autor y el back office).</summary>
        public DateTime? HiddenAt { get; set; }

        /// <summary>ES: Motivo de moderación (ver <see cref="FeedModerationReasons"/>).</summary>
        [MaxLength(24)]
        public string? ModerationReason { get; set; }

        /// <summary>ES: Revisada por un moderador (se borra si el autor la edita).</summary>
        public DateTime? ReviewedAt { get; set; }

        public Guid? ReviewedById { get; set; }

        [MaxLength(300)]
        public string? HiddenReason { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
    }

    /// <summary>ES: Imagen de una publicación (en S3; sin bucket configurado, en la base de datos).</summary>
    [Table("FeedPostImage")]
    public class FeedPostImage
    {
        [Key]
        public Guid FeedPostImageId { get; set; }

        public Guid FeedPostId { get; set; }

        public int Position { get; set; }

        [MaxLength(40)]
        public string ContentType { get; set; } = "image/jpeg";

        public int SizeBytes { get; set; }

        /// <summary>ES: Contenido de las imágenes guardadas en la base de datos; vacío si está en S3.</summary>
        public byte[] Data { get; set; } = Array.Empty<byte>();

        /// <summary>ES: Ruta en S3 (/images/feed/...); null si la imagen está en <see cref="Data"/>.</summary>
        [MaxLength(200)]
        public string? StorageKey { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Reacción de un usuario a una publicación (una por usuario, se puede cambiar).</summary>
    [Table("FeedReaction")]
    public class FeedReaction
    {
        [Key]
        public Guid FeedReactionId { get; set; }

        public Guid FeedPostId { get; set; }

        public Guid UserId { get; set; }

        /// <summary>ES: like | clap | strength | precision | fire.</summary>
        [MaxLength(12)]
        public string Kind { get; set; } = FeedReactionKinds.Like;

        public DateTime CreatedAt { get; set; }
    }

    [Table("FeedComment")]
    public class FeedComment
    {
        [Key]
        public Guid FeedCommentId { get; set; }

        public Guid FeedPostId { get; set; }

        public Guid AuthorId { get; set; }

        /// <summary>ES: Comentario al que responde (un solo nivel: las respuestas cuelgan del comentario principal).</summary>
        public Guid? ParentCommentId { get; set; }

        /// <summary>ES: A quién se le responde (puede ser el autor de otra respuesta del mismo hilo).</summary>
        public Guid? ReplyToUserId { get; set; }

        [MaxLength(2000)]
        public string Text { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }

        /// <summary>ES: Oculto por un moderador (UTC). Nadie lo ve; se puede restaurar.</summary>
        public DateTime? HiddenAt { get; set; }

        [MaxLength(300)]
        public string? HiddenReason { get; set; }

        /// <summary>ES: Reportes abiertos del comentario.</summary>
        public int ReportCount { get; set; }
    }

    /// <summary>ES: Reacción de un usuario a un comentario (una por usuario, se puede cambiar).</summary>
    [Table("FeedCommentReaction")]
    public class FeedCommentReaction
    {
        [Key]
        public Guid FeedCommentReactionId { get; set; }

        public Guid FeedCommentId { get; set; }

        public Guid UserId { get; set; }

        /// <summary>ES: like | clap | strength | precision | fire.</summary>
        [MaxLength(12)]
        public string Kind { get; set; } = FeedReactionKinds.Like;

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Reporte de una publicación; el back office la oculta o descarta el reporte.</summary>
    [Table("FeedReport")]
    public class FeedReport
    {
        [Key]
        public Guid FeedReportId { get; set; }

        public Guid FeedPostId { get; set; }

        public Guid ReporterId { get; set; }

        /// <summary>ES: spam | offensive | false | privacy | other.</summary>
        [MaxLength(20)]
        public string Reason { get; set; } = "other";

        [MaxLength(500)]
        public string? Details { get; set; }

        /// <summary>ES: open | dismissed | actioned.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "open";

        public Guid? ResolvedById { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Un usuario sigue a otro (libre, sin aprobación).</summary>
    [Table("UserFollow")]
    public class UserFollow
    {
        [Key]
        public Guid UserFollowId { get; set; }

        public Guid FollowerId { get; set; }

        public Guid FollowedId { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Etiqueta (#) de una publicación. Tag es la clave normalizada; Display, como se escribió.</summary>
    [Table("FeedPostTag")]
    public class FeedPostTag
    {
        [Key]
        public Guid FeedPostTagId { get; set; }

        public Guid FeedPostId { get; set; }

        [MaxLength(60)]
        public string Tag { get; set; } = string.Empty;

        [MaxLength(60)]
        public string Display { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// ES: Mención (@) en una publicación o en un comentario. Name es el nombre tal como quedó escrito en
    /// el texto ("@Laura Gómez"), para poder enlazarlo aunque la persona cambie de nombre.
    /// </summary>
    [Table("FeedMention")]
    public class FeedMention
    {
        [Key]
        public Guid FeedMentionId { get; set; }

        public Guid FeedPostId { get; set; }

        /// <summary>ES: Null si la mención está en el texto de la publicación.</summary>
        public Guid? FeedCommentId { get; set; }

        public Guid UserId { get; set; }

        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Publicación guardada por un usuario (solo la ve quien la guardó).</summary>
    [Table("FeedSavedPost")]
    public class FeedSavedPost
    {
        [Key]
        public Guid FeedSavedPostId { get; set; }

        public Guid UserId { get; set; }

        public Guid FeedPostId { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// ES: Bloqueo en la comunidad: quien bloquea y el bloqueado dejan de verse (publicaciones, comentarios,
    /// búsquedas y menciones) y no pueden seguirse.
    /// </summary>
    [Table("UserBlock")]
    public class UserBlock
    {
        [Key]
        public Guid UserBlockId { get; set; }

        public Guid BlockerId { get; set; }

        public Guid BlockedId { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Reporte de un comentario; un moderador lo oculta o descarta el reporte.</summary>
    [Table("FeedCommentReport")]
    public class FeedCommentReport
    {
        [Key]
        public Guid FeedCommentReportId { get; set; }

        public Guid FeedCommentId { get; set; }

        public Guid FeedPostId { get; set; }

        public Guid ReporterId { get; set; }

        /// <summary>ES: spam | offensive | offtopic | false | privacy | other.</summary>
        [MaxLength(20)]
        public string Reason { get; set; } = "other";

        [MaxLength(500)]
        public string? Details { get; set; }

        /// <summary>ES: open | dismissed | actioned.</summary>
        [MaxLength(12)]
        public string Status { get; set; } = "open";

        public Guid? ResolvedById { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public static class FeedAudiences
    {
        public const string Global = "global";
        public const string National = "national";
        public const string Regional = "regional";
        public const string Team = "team";
        public const string Followers = "followers";

        public static readonly string[] All = { Global, National, Regional, Team, Followers };

        public static string? Normalize(string? v) => (v ?? "").Trim().ToLowerInvariant() switch
        {
            "global" => Global,
            "national" or "nacional" => National,
            "regional" or "region" => Regional,
            "team" or "equipo" => Team,
            "followers" or "seguidores" => Followers,
            _ => null,
        };
    }

    public static class FeedReactionKinds
    {
        public const string Like = "like";
        public const string Clap = "clap";
        public const string Strength = "strength";
        public const string Precision = "precision";
        public const string Fire = "fire";

        public static readonly string[] All = { Like, Clap, Strength, Precision, Fire };

        public static string? Normalize(string? v)
        {
            var k = (v ?? "").Trim().ToLowerInvariant();
            return All.Contains(k) ? k : null;
        }
    }

    /// <summary>ES: Acción de un moderador sobre una publicación (historial de moderación).</summary>
    [Table("FeedModerationLog")]
    public class FeedModerationLog
    {
        [Key]
        public Guid FeedModerationLogId { get; set; }

        public Guid FeedPostId { get; set; }

        /// <summary>ES: Comentario moderado (null si la acción fue sobre la publicación).</summary>
        public Guid? FeedCommentId { get; set; }

        public Guid ModeratorId { get; set; }

        /// <summary>ES: approve | hide | restore | dismiss | delete.</summary>
        [MaxLength(12)]
        public string Action { get; set; } = "approve";

        [MaxLength(24)]
        public string? Reason { get; set; }

        [MaxLength(300)]
        public string? Note { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>ES: Motivos para ocultar una publicación (normas de la comunidad).</summary>
    public static class FeedModerationReasons
    {
        public const string OffTopic = "fuera_de_contexto";
        public const string Disrespect = "irrespetuoso";
        public const string Spam = "spam";
        public const string Privacy = "privacidad";
        public const string False = "falso";
        public const string Other = "otro";

        public static readonly string[] All = { OffTopic, Disrespect, Spam, Privacy, False, Other };

        public static string? Normalize(string? v)
        {
            var k = (v ?? "").Trim().ToLowerInvariant();
            return All.Contains(k) ? k : null;
        }

        public static string Label(string? v) => v switch
        {
            OffTopic => "No tiene relación con el deporte",
            Disrespect => "Irrespetuosa u ofensiva",
            Spam => "Spam o publicidad",
            Privacy => "Expone datos o imágenes de alguien sin permiso",
            False => "Información falsa",
            _ => "Incumple las normas de la comunidad",
        };
    }

    public static class FeedReportReasons
    {
        public static readonly string[] All = { "spam", "offensive", "offtopic", "false", "privacy", "other" };

        public static string Normalize(string? v)
        {
            var k = (v ?? "").Trim().ToLowerInvariant();
            return All.Contains(k) ? k : "other";
        }

        public static string Label(string? v) => v switch
        {
            "spam" => "Spam o publicidad",
            "offensive" => "Ofensivo o acoso",
            "offtopic" => "No tiene que ver con el boccia",
            "false" => "Información falsa",
            "privacy" => "Expone datos o imágenes de alguien sin permiso",
            _ => "Otro motivo",
        };
    }
}
