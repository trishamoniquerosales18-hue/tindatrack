using System;
using System.Data;
using System.Data.SqlClient;

namespace TindaTrack
{
    /// <summary>
    /// Writes one row to dbo.StockMovements. Every stock change in the app goes
    /// through this helper so the movement log stays complete.
    /// </summary>
    internal static class StockLedger
    {
        public static void Insert(
            SqlConnection con,
            SqlTransaction tx,
            int productId,
            string movementType,
            int delta,
            int before,
            int after,
            decimal? unitCost,
            string reason,
            string referenceType,
            int? referenceId,
            string note,
            string performedBy,
            DateTime occurredOn)
        {
            const string sql = @"
INSERT INTO dbo.StockMovements
    (ProductID, MovementType, QuantityDelta, QuantityBefore, QuantityAfter,
     UnitCost, Reason, ReferenceType, ReferenceID, Note, PerformedBy, OccurredOn)
VALUES
    (@ProductID, @Type, @Delta, @Before, @After,
     @UnitCost, @Reason, @RefType, @RefID, @Note, @PerformedBy, @OccurredOn);";

            using (SqlCommand cmd = new SqlCommand(sql, con, tx))
            {
                cmd.Parameters.AddWithValue("@ProductID", productId);
                cmd.Parameters.AddWithValue("@Type", movementType);
                cmd.Parameters.AddWithValue("@Delta", delta);
                cmd.Parameters.AddWithValue("@Before", before);
                cmd.Parameters.AddWithValue("@After", after);
                cmd.Parameters.AddWithValue("@UnitCost",
                    unitCost.HasValue ? (object)unitCost.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@Reason", ValueOrDbNull(reason));
                cmd.Parameters.AddWithValue("@RefType", ValueOrDbNull(referenceType));
                cmd.Parameters.AddWithValue("@RefID",
                    referenceId.HasValue ? (object)referenceId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@Note", ValueOrDbNull(note));
                cmd.Parameters.AddWithValue("@PerformedBy", ValueOrDbNull(performedBy));
                cmd.Parameters.AddWithValue("@OccurredOn", occurredOn);

                cmd.ExecuteNonQuery();
            }
        }

        private static object ValueOrDbNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim();
        }
    }
}
