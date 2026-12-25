namespace RistoranteRumble
{
    public static class OrderText
    {
        /// <summary>Hurry is marked with a sign as well, so nobody has to tell it by color.</summary>
        public static string Describe(OrderData order, int secondsLeft, DayPhaseSettingsSO settings, string separator)
        {
            string dish = RecipeDatabase.Instance.GetRecipe(order.RecipeIndex).recipeName;
            string hurry = secondsLeft <= settings.hurryBelowSeconds ? "! " : "";
            return $"{hurry}{dish}{separator}{secondsLeft} s";
        }
    }
}
