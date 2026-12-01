
using System;
using UnityEngine;

public enum QuizDifficulty
{
    Easy,
    Medium,
    Hard
}

[Serializable]
public sealed class ClassroomSettings
{
    private const string SaveKey = "BioVisionAR.ClassroomSettings.v1";

    // Available cell types
    public bool animalCell = true;
    public bool plantCell = true;
    public bool bacterialCell = true;
    public bool fungalCell = true;

    // Student permissions
    public bool allowQRScanning = true;
    public bool allowPlanePlacement = true;
    public bool allowCrossSection = true;
    public bool showOrganelleDescriptions = true;
    public bool allowQuiz = true;

    // Quiz preferences
    public QuizDifficulty quizDifficulty = QuizDifficulty.Medium;
    public int questionCount = 10;

    public bool HasAvailableCell =>
        animalCell || plantCell || bacterialCell || fungalCell;

    public bool IsValid()
    {
        return HasAvailableCell &&
               Enum.IsDefined(typeof(QuizDifficulty), quizDifficulty) &&
               (questionCount == 5 ||
                questionCount == 10 ||
                questionCount == 15 ||
                questionCount == 20);
    }

    public static ClassroomSettings Load()
    {
        if (!PlayerPrefs.HasKey(SaveKey))
            return new ClassroomSettings();

        try
        {
            string json = PlayerPrefs.GetString(SaveKey);

            ClassroomSettings settings =
                JsonUtility.FromJson<ClassroomSettings>(json);

            if (settings != null && settings.IsValid())
                return settings;
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                "Could not load classroom settings: " + exception.Message);
        }

        return new ClassroomSettings();
    }

    public bool Save()
    {
        if (!IsValid())
            return false;

        string json = JsonUtility.ToJson(this);

        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();

        Debug.Log("Classroom settings saved.");

        return true;
    }
}
