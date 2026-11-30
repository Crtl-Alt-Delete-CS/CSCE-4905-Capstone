public enum UserMode
{
    Student,
    TeacherAdmin
}

public sealed class UserModeManager
{
    public UserMode? CurrentMode { get; private set; }

    public bool HasSelectedMode => CurrentMode.HasValue;

    public bool IsTeacher =>
        CurrentMode == UserMode.TeacherAdmin;

    public void Select(UserMode mode)
    {
        CurrentMode = mode;
    }

    public void Clear()
    {
        CurrentMode = null;
    }
}