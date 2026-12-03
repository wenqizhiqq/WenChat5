using System.Windows;
using System.Windows.Controls;
using WenChat5.Models;

namespace WenChat5.Views;

public class ChatMessageTemplateSelector : DataTemplateSelector
{
    public DataTemplate? UserTemplate { get; set; }
    public DataTemplate? ThinkingTemplate { get; set; }
    public DataTemplate? AssistantTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container)
    {
        if (item is ChatMessage message)
        {
            return message.Role switch
            {
                ChatMessageRole.User => UserTemplate,
                ChatMessageRole.Thinking => ThinkingTemplate,
                ChatMessageRole.Assistant => AssistantTemplate,
                _ => base.SelectTemplate(item, container)
            };
        }
        return base.SelectTemplate(item, container);
    }
}
