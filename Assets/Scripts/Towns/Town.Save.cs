using System;
using System.Linq;

public partial class Town
{
    internal CampaignSave.Settlement CaptureSettlement(Func<Unit, int> id) => new CampaignSave.Settlement
    {
        tile = GameManager.SaveTile(curHex), warehouse = warehouse, crosses = crossNum, bells = bellNum,
        hammers = hammers, customsTaxCollected = CustomsTaxCollected, lastTurn = lastAccumulatedTurn,
        workers = buildingWorkers.Select(worker => id(worker)).ToArray(),
        student = id(trainingStudent), teacher = id(trainingTeacher), training = trainingTurns,
        buildingLevels = buildingLevels, constructionTurns = constructionTurns,
        constructionBuilding = construction.HasValue ? (int)construction.Value : -1
    };

    internal void RestoreSettlement(CampaignSave.Settlement save, Unit[] units)
    {
        warehouse = save.warehouse;
        crossNum = save.crosses;
        bellNum = save.bells;
        hammers = save.hammers;
        CustomsTaxCollected = save.customsTaxCollected;
        lastAccumulatedTurn = save.lastTurn;
        for (int i = 0; i < buildingWorkers.Length; i++) buildingWorkers[i] = (LandUnit)units[save.workers[i]];
        trainingStudent = (LandUnit)units[save.student];
        trainingTeacher = (LandUnit)units[save.teacher];
        trainingTurns = save.training;
        RestoreConstruction(save);
        RecalculateYield();
        PreviewBuildingTurn();
    }
}
