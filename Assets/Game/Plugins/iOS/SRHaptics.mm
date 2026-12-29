#import <UIKit/UIKit.h>

// The taps of SpeedRunner.Gameplay.PhoneMotor; the numbers are those of HapticPulse: 0 light, 1 medium, 2 double, 3 heavy.
static void SRTap(UIImpactFeedbackStyle style)
{
    UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:style];
    [generator prepare];
    [generator impactOccurred];
}

extern "C" void SRHapticPlay(int pulse)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        switch (pulse)
        {
            case 0:
                SRTap(UIImpactFeedbackStyleLight);
                break;
            case 1:
                SRTap(UIImpactFeedbackStyleMedium);
                break;
            case 2:
                SRTap(UIImpactFeedbackStyleMedium);
                dispatch_after(dispatch_time(DISPATCH_TIME_NOW, (int64_t)(0.12 * NSEC_PER_SEC)), dispatch_get_main_queue(), ^{
                    SRTap(UIImpactFeedbackStyleMedium);
                });
                break;
            default:
                SRTap(UIImpactFeedbackStyleHeavy);
                break;
        }
    });
}
