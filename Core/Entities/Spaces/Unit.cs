namespace NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

public class Unit
{
    public int Id { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public int SpaceId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string UnitType { get; set; } = "desk";
    public string? Name { get; set; }
    public string? Zone { get; set; }
    public int Capacity { get; set; } = 1;
    public decimal? DailyPrice { get; set; }
    public decimal? HourlyPrice { get; set; }
    public bool IsBlocked { get; set; } = false;
    public decimal? PlanX { get; set; }
    public decimal? PlanY { get; set; }
}
