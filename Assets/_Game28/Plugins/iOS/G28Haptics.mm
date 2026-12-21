// Haptic feedback for iOS. Called from Game28.Game.Haptics (Audio.cs). Kinds: 0 tick, 1 light, 2 medium, 3 heavy, 4 success, 5 warning.
#import <UIKit/UIKit.h>

extern "C" void _G28Haptic(int kind)
{
    static UISelectionFeedbackGenerator *selection;
    static UIImpactFeedbackGenerator *light, *medium, *heavy;
    static UINotificationFeedbackGenerator *notify;
    if (!selection)
    {
        selection = [[UISelectionFeedbackGenerator alloc] init];
        light = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        medium = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
        heavy = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleHeavy];
        notify = [[UINotificationFeedbackGenerator alloc] init];
    }
    switch (kind)
    {
        case 0: [selection selectionChanged]; break;
        case 1: [light impactOccurred]; break;
        case 2: [medium impactOccurred]; break;
        case 3: [heavy impactOccurred]; break;
        case 4: [notify notificationOccurred:UINotificationFeedbackTypeSuccess]; break;
        case 5: [notify notificationOccurred:UINotificationFeedbackTypeWarning]; break;
    }
}
