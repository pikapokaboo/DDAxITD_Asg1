using UnityEngine;
using TMPro;

public class TogglePassword : MonoBehaviour
{
    public TMP_InputField passwordInput;
    
    private bool isPasswordVisible = false;

    public void ToggleVisibility()
    {
        isPasswordVisible = !isPasswordVisible;

        if (isPasswordVisible)
        {
            passwordInput.contentType = TMP_InputField.ContentType.Standard;
        }
        else
        {
            passwordInput.contentType = TMP_InputField.ContentType.Password;
        }

        passwordInput.ForceLabelUpdate();
    }
}
