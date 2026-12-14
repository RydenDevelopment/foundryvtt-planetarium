using Microsoft.Data.Sqlite;
using MySql.Data.MySqlClient;

namespace Planetarium.Data;

/// <summary>Which database rule refused a change.</summary>
public enum ConstraintViolation
{
    /// <summary>Not a constraint error.</summary>
    None,

    /// <summary>A primary or unique key: the name or label is taken.</summary>
    Duplicate,

    /// <summary>A foreign key: the row is still used (ON DELETE RESTRICT), or points at a row that doesn't exist.</summary>
    ForeignKey,
}

/// <summary>
/// Recognises the database's own constraint errors, so the UI can say "that name is taken" or "still in use"
/// instead of showing a driver message. The database enforces the rules; this only names them.
/// </summary>
public static class DbConstraint
{
    public static ConstraintViolation Classify(Exception exception)
    {
        for (Exception? e = exception; e is not null; e = e.InnerException)
        {
            switch (e)
            {
                // MySQL: 1062 duplicate key; 1451 parent row still referenced; 1452 referenced row missing.
                case MySqlException { Number: 1062 }:
                    return ConstraintViolation.Duplicate;
                case MySqlException { Number: 1451 or 1452 }:
                    return ConstraintViolation.ForeignKey;
                // SQLite: SQLITE_CONSTRAINT (19) with the extended code for a unique key (2067),
                // primary key (1555) or foreign key (787; 1811 when an ON DELETE RESTRICT action refuses).
                case SqliteException { SqliteErrorCode: 19, SqliteExtendedErrorCode: 2067 or 1555 }:
                    return ConstraintViolation.Duplicate;
                case SqliteException { SqliteErrorCode: 19 } sqlite
                    when sqlite.SqliteExtendedErrorCode is 787 || sqlite.Message.Contains("FOREIGN KEY", StringComparison.Ordinal):
                    return ConstraintViolation.ForeignKey;
            }
        }

        return ConstraintViolation.None;
    }
}
