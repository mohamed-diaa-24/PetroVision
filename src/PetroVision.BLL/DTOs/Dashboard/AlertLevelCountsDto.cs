namespace PetroVision.BLL.DTOs;

public class AlertLevelCountsDto
{
    public int Low { get; set; }
    public int Medium { get; set; }
    public int High { get; set; }                       // smoke: a possible fire in its early stage
}
