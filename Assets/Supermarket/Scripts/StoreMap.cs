using UnityEngine;

namespace Supermarket
{
    /// <summary>
    /// Top-down layout of the store, in metres. X runs left to right, Z runs from the
    /// bottom wall (z = 0) into the store. Every Rect here is (x, z), not (x, y).
    /// Change numbers here, then run Tools > Supermarket > Build Scene again.
    /// </summary>
    public static class StoreMap
    {
        public const float Width = 24f;
        public const float Depth = 16f;
        public const float WallHeight = 3f;
        public const float WallThickness = 0.2f;
        public const float EarHeight = 1.6f;

        // Door: in the bottom wall, on the left.
        public const float DoorCenterX = 3.0f;
        public const float DoorWidth = 1.8f;
        public static float DoorLeft => DoorCenterX - DoorWidth * 0.5f;
        public static float DoorRight => DoorCenterX + DoorWidth * 0.5f;

        // Checkout counter: in the middle of the store.
        public static readonly Rect Counter = Rect.MinMaxRect(10.8f, 7.6f, 13.2f, 8.4f);
        // Bagging area: right of the counter.
        public static readonly Rect Bagging = Rect.MinMaxRect(13.5f, 7.6f, 15.0f, 8.4f);
        // Shelves along the whole top wall.
        public static readonly Rect TopShelf = Rect.MinMaxRect(0.8f, 15.2f, 23.2f, 16.0f);
        // Column of shelves on the left.
        public static readonly Rect LeftShelf = Rect.MinMaxRect(0.0f, 4.0f, 0.8f, 15.2f);
        // Column of freezers on the right wall.
        public static readonly Rect Freezer = Rect.MinMaxRect(23.2f, 1.5f, 24.0f, 15.2f);
        // Shelves along the bottom wall, right of the door (behind the cashier).
        public static readonly Rect BackShelf = Rect.MinMaxRect(6.0f, 0.0f, 23.2f, 0.8f);
        // Walkable strip outside the door where the player starts.
        public static readonly Rect Porch = Rect.MinMaxRect(1.5f, -4.0f, 4.5f, 0.0f);

        // The cashier stands on the door side of the counter, facing the top wall.
        public static readonly Vector3 CashierSpot = new Vector3(12.0f, 0f, 6.9f);
        public static readonly Vector3 PlayerSpawn = new Vector3(DoorCenterX, 0f, -3.0f);

        // Where customers walk: just inside and outside the door, and at the counter
        // (they stand on the far side of it, facing the cashier).
        public static readonly Vector3 DoorInside = new Vector3(DoorCenterX, 0f, 1.2f);
        // Where a customer stops and waits for the cashier's decision; far enough from
        // the door that it stays shut until they are let go.
        public static readonly Vector3 DoorWaiting = new Vector3(DoorCenterX, 0f, 2.4f);
        public static readonly Vector3 DoorOutside = new Vector3(DoorCenterX, 0f, -2.5f);
        public static readonly Vector3 CustomerAtCounter = new Vector3(12.0f, 0f, 9.1f);
        public static readonly Vector3 CheckoutApproach = new Vector3(12.0f, 0f, 10.2f);

        public static Vector3 Center(Rect r, float y)
        {
            return new Vector3(r.center.x, y, r.center.y);
        }
    }
}
