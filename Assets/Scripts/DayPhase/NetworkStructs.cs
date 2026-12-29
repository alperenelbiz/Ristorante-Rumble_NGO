using System;
using Unity.Netcode;

namespace RistoranteRumble
{
    public enum CookingStatus : byte
    {
        Idle = 0,
        Cooking = 1,
        Done = 2,
        Burned = 3,
        /// <summary>A recipe is chosen, but not all of its ingredients are here yet.</summary>
        Waiting = 4
    }

    public enum CarriedItemType : byte
    {
        None = 0,
        Ingredient = 1,
        Dish = 2
    }

    public struct OrderData : INetworkSerializable, IEquatable<OrderData>
    {
        public ulong CustomerId;
        public int RecipeIndex;
        public double ExpiresAtServerTime;
        /// <summary>How long the customer waits in total, in seconds.</summary>
        public float Patience;

        public float SecondsLeft(double serverTime) => (float)Math.Max(0, ExpiresAtServerTime - serverTime);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref CustomerId);
            serializer.SerializeValue(ref RecipeIndex);
            serializer.SerializeValue(ref ExpiresAtServerTime);
            serializer.SerializeValue(ref Patience);
        }

        public bool Equals(OrderData other) =>
            CustomerId == other.CustomerId &&
            RecipeIndex == other.RecipeIndex &&
            ExpiresAtServerTime == other.ExpiresAtServerTime &&
            Patience == other.Patience;
        public override int GetHashCode() => HashCode.Combine(CustomerId, RecipeIndex, ExpiresAtServerTime, Patience);
    }

    public struct CookingStationData : INetworkSerializable, IEquatable<CookingStationData>
    {
        public int StationId;
        /// <summary>-1 = idle</summary>
        public int RecipeIndex;
        /// <summary>0-1 progress</summary>
        public float CookProgress;
        public CookingStatus Status;
        /// <summary>One bit for each ingredient that was brought, in the order of RecipeSO.EachIngredient.</summary>
        public int Delivered;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref StationId);
            serializer.SerializeValue(ref RecipeIndex);
            serializer.SerializeValue(ref CookProgress);
            byte status = (byte)Status;
            serializer.SerializeValue(ref status);
            Status = (CookingStatus)status;
            serializer.SerializeValue(ref Delivered);
        }

        public bool Equals(CookingStationData other) =>
            StationId == other.StationId &&
            RecipeIndex == other.RecipeIndex &&
            CookProgress == other.CookProgress &&
            Status == other.Status &&
            Delivered == other.Delivered;
        public override int GetHashCode() => HashCode.Combine(StationId, RecipeIndex, CookProgress, Status, Delivered);
    }

    public struct CarriedItemData : INetworkSerializable, IEquatable<CarriedItemData>
    {
        public CarriedItemType ItemType;
        /// <summary>Index into RecipeDatabase (ingredient or recipe)</summary>
        public int ItemIndex;

        public bool IsEmpty => ItemType == CarriedItemType.None;

        public static CarriedItemData Empty => new() { ItemType = CarriedItemType.None, ItemIndex = -1 };

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            byte itemType = (byte)ItemType;
            serializer.SerializeValue(ref itemType);
            ItemType = (CarriedItemType)itemType;
            serializer.SerializeValue(ref ItemIndex);
        }

        public bool Equals(CarriedItemData other) => ItemType == other.ItemType && ItemIndex == other.ItemIndex;
        public override int GetHashCode() => HashCode.Combine(ItemType, ItemIndex);
    }
}
