namespace LastHaven.Quests
{
    /// <summary>Bir görevin durumu. Sıra önemli: QuestObjectActivator "en az bu durum" diye karşılaştırır.</summary>
    public enum QuestState
    {
        NotStarted,
        Active,
        ReadyToTurnIn,
        Completed
    }
}
