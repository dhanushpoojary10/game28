namespace Game28.Core
{
    /// <summary>
    /// Where the people at a shared table sit, in the order they joined (the host first). Computer players take the other seats.
    /// Partners sit opposite each other (seats 0 and 2, seats 1 and 3).
    /// </summary>
    public static class SeatPlanner
    {
        /// <summary>
        /// Seat of each person: 1 person plays seat 0; 2 people sit on opposite teams (0 and 1); 3 people: the first two are partners
        /// (0 and 2) and the third (1) gets a computer partner; 4 people fill every seat.
        /// </summary>
        public static int[] Seats(int people)
        {
            switch (people)
            {
                case 1: return new[] { 0 };
                case 2: return new[] { 0, 1 };
                case 3: return new[] { 0, 2, 1 };
                case 4: return new[] { 0, 1, 2, 3 };
                default: throw new System.ArgumentOutOfRangeException(nameof(people), "A table seats 1 to 4 people.");
            }
        }
    }
}
