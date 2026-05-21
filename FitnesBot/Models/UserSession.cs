namespace FitnesBot.Models 
{
    public class UserSession
    {
        public Exercise[] currentPublicExercises = new Exercise[0];
        public int currentExerciseIndex = 0;
        public Exercise[] mySavedExercises = new Exercise[0];
        public string currentState = "";
        public string editingExerciseId = "";
        public string viewingDay = "";
    }
}