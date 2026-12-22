// Haptic feedback for iOS. Called from Game28.Game.Haptics (Audio.cs). Kinds: 0 tick, 1 light, 2 medium, 3 heavy, 4 success, 5 warning, 6 turn (two soft ticks 60 ms apart).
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
        case 6:
            [medium impactOccurred];
            dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(0.06 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{ [light impactOccurred]; });
            break;
    }
}
