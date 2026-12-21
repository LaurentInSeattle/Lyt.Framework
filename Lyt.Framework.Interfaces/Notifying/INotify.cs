namespace Lyt.Framework.Interfaces.Notifying;

using Lyt.Framework.Interfaces.Binding;

public interface INotify
{
    Guid Notify(
        string title, 
        string message, 
        int dismissDelay = 2_500,
        InformationLevel level = InformationLevel.Info,
        bool localizationRequired = true );

    void Dismiss(Guid messageId);
}
