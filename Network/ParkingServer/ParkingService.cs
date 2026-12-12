using Microsoft.Data.SqlClient;

namespace Parking_System.Network;

public class ParkingService
{
    private const decimal RatePerHour = 50;
    private readonly object _bookingLock = new();
    private readonly object _statsLock = new();
    private int _entries;
    private int _exits;

    public (int Entries, int Exits) GetStats()
    {
        lock (_statsLock) return (_entries, _exits);
    }

    public int CountFreeSlots()
    {
        using SqlConnection con = DatabaseHelper.GetConnection();
        con.Open();
        using SqlCommand cmd = new("SELECT COUNT(*) FROM Slots WHERE Status = 'Free'", con);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public string Entry(string plate)
    {
        lock (_bookingLock)
        {
            using SqlConnection con = DatabaseHelper.GetConnection();
            con.Open();
            using SqlTransaction tx = con.BeginTransaction();

            try
            {
                int vehicleId;
                using (SqlCommand cmd = new("SELECT VehicleId FROM Vehicles WHERE Plate = @P", con, tx))
                {
                    cmd.Parameters.AddWithValue("@P", plate);
                    object? r = cmd.ExecuteScalar();
                    if (r == null)
                    {
                        tx.Rollback();
                        return "ERR|Vehicle not registered";
                    }
                    vehicleId = Convert.ToInt32(r);
                }

                using (SqlCommand cmd = new("SELECT COUNT(*) FROM Tickets WHERE VehicleId = @V AND ExitTime IS NULL", con, tx))
                {
                    cmd.Parameters.AddWithValue("@V", vehicleId);
                    if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
                    {
                        tx.Rollback();
                        return "ERR|Vehicle is already inside";
                    }
                }

                int slotId;
                string slotNumber;
                using (SqlCommand cmd = new("SELECT TOP 1 SlotId, SlotNumber FROM Slots WHERE Status = 'Free' ORDER BY SlotId", con, tx))
                using (SqlDataReader rd = cmd.ExecuteReader())
                {
                    if (!rd.Read())
                    {
                        rd.Close();
                        tx.Rollback();
                        return "ERR|Parking is full";
                    }
                    slotId = rd.GetInt32(0);
                    slotNumber = rd.GetString(1);
                }

                int ticketId;
                using (SqlCommand cmd = new(
                    "INSERT INTO Tickets (VehicleId, SlotId, EntryTime, Fee, Paid) " +
                    "OUTPUT INSERTED.TicketId VALUES (@V, @S, @T, 0, 0)", con, tx))
                {
                    cmd.Parameters.AddWithValue("@V", vehicleId);
                    cmd.Parameters.AddWithValue("@S", slotId);
                    cmd.Parameters.AddWithValue("@T", DateTime.Now);
                    ticketId = Convert.ToInt32(cmd.ExecuteScalar());
                }

                using (SqlCommand cmd = new("UPDATE Slots SET Status = 'Occupied' WHERE SlotId = @S AND Status = 'Free'", con, tx))
                {
                    cmd.Parameters.AddWithValue("@S", slotId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("This slot is no longer available.");
                }

                tx.Commit();
                lock (_statsLock) _entries++;
                return $"OK|{slotNumber}|{ticketId}";
            }
            catch (Exception ex)
            {
                try
                {
                    tx.Rollback();
                }
                catch (InvalidOperationException rollbackEx)
                {
                    return "ERR|" + ex.Message + " (rollback: " + rollbackEx.Message + ")";
                }
                return "ERR|" + ex.Message;
            }
        }
    }

    public string Exit(string plate)
    {
        lock (_bookingLock)
        {
            using SqlConnection con = DatabaseHelper.GetConnection();
            con.Open();
            using SqlTransaction tx = con.BeginTransaction();

            try
            {
                int ticketId;
                int slotId;
                string slotNumber;
                DateTime entryTime;

                using (SqlCommand cmd = new(@"
                    SELECT t.TicketId, t.SlotId, s.SlotNumber, t.EntryTime
                    FROM Tickets t
                    JOIN Vehicles v ON t.VehicleId = v.VehicleId
                    JOIN Slots s ON t.SlotId = s.SlotId
                    WHERE v.Plate = @P AND t.ExitTime IS NULL", con, tx))
                {
                    cmd.Parameters.AddWithValue("@P", plate);
                    using SqlDataReader rd = cmd.ExecuteReader();
                    if (!rd.Read())
                    {
                        rd.Close();
                        tx.Rollback();
                        return "ERR|No active ticket for this plate";
                    }
                    ticketId = rd.GetInt32(0);
                    slotId = rd.GetInt32(1);
                    slotNumber = rd.GetString(2);
                    entryTime = rd.GetDateTime(3);
                }

                decimal fee = Math.Ceiling((decimal)(DateTime.Now - entryTime).TotalHours) * RatePerHour;

                using (SqlCommand cmd = new("UPDATE Tickets SET ExitTime = @E, Fee = @F WHERE TicketId = @T AND ExitTime IS NULL", con, tx))
                {
                    cmd.Parameters.AddWithValue("@E", DateTime.Now);
                    cmd.Parameters.AddWithValue("@F", fee);
                    cmd.Parameters.AddWithValue("@T", ticketId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("Ticket is no longer active");
                }

                using (SqlCommand cmd = new("UPDATE Slots SET Status = 'Free' WHERE SlotId = @S", con, tx))
                {
                    cmd.Parameters.AddWithValue("@S", slotId);
                    cmd.ExecuteNonQuery();
                }

                tx.Commit();
                lock (_statsLock) _exits++;
                return $"OK|{slotNumber}|{fee:0.00}";
            }
            catch (Exception ex)
            {
                try
                {
                    tx.Rollback();
                }
                catch (InvalidOperationException rollbackEx)
                {
                    return "ERR|" + ex.Message + " (rollback: " + rollbackEx.Message + ")";
                }
                return "ERR|" + ex.Message;
            }
        }
    }
}