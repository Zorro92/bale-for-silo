//! Static UI washes and alpha masks. Interpolate and composite in encoded sRGB, then
//! use the video stage's R2 threshold to quantize once into straight BGRA8.

use crate::tonemap::cpu::r2_threshold;

#[repr(C)]
#[derive(Clone, Copy)]
struct Stop {
    offset: f32,
    bgra: [f32; 4], // levels in [0, 255]; alpha is coverage
}

#[repr(C)]
pub struct Gradient {
    start: [f32; 2],
    end: [f32; 2],
    stops: *const Stop,
    count: usize,
}

struct Ramp<'a> {
    // Projection onto the gradient axis in relative bounding-box coordinates.
    axis: [f32; 2],
    origin: f32,
    stops: &'a [Stop],
}

impl<'a> Ramp<'a> {
    fn new(start: [f32; 2], end: [f32; 2], stops: &'a [Stop]) -> Option<Self> {
        let dx = end[0] - start[0];
        let dy = end[1] - start[1];
        let length_squared = dx * dx + dy * dy;
        if !length_squared.is_finite()
            || length_squared <= 0.0
            || stops
                .windows(2)
                .any(|pair| pair[0].offset >= pair[1].offset)
            || stops.iter().any(|s| {
                !(0.0..=1.0).contains(&s.offset)
                    || s.bgra.iter().any(|c| !(0.0..=255.0).contains(c))
            })
        {
            return None;
        }
        let axis = [dx / length_squared, dy / length_squared];
        let origin = -(start[0] * axis[0] + start[1] * axis[1]);
        Some(Self {
            axis,
            origin,
            stops,
        })
    }

    fn sample(&self, x: f32, y: f32) -> [f32; 4] {
        let t = self.origin + self.axis[0] * x + self.axis[1] * y;
        let mut left = &self.stops[0];
        for right in &self.stops[1..] {
            if t <= right.offset {
                let fraction = ((t - left.offset) / (right.offset - left.offset)).max(0.0);
                return std::array::from_fn(|c| {
                    left.bgra[c] + fraction * (right.bgra[c] - left.bgra[c])
                });
            }
            left = right;
        }
        left.bgra
    }
}

#[derive(Clone, Copy)]
enum Output {
    Gradient,
    Opaque,
    Mask,
}

impl Output {
    fn sample(self, ramp: &Ramp<'_>, under: Option<&Ramp<'_>>, x: f32, y: f32) -> [f32; 4] {
        let top = ramp.sample(x, y);
        match self {
            Self::Gradient => top,
            Self::Opaque => {
                let bottom = under.map_or([0.0; 4], |r| r.sample(x, y));
                let coverage = top[3] / 255.0;
                let remaining = (1.0 - coverage) * bottom[3] / 255.0;
                [
                    top[0] * coverage + bottom[0] * remaining,
                    top[1] * coverage + bottom[1] * remaining,
                    top[2] * coverage + bottom[2] * remaining,
                    255.0,
                ]
            }
            Self::Mask => {
                let vertical = under.map_or(255.0, |r| r.sample(x, y)[3]);
                [255.0, 255.0, 255.0, top[3] * vertical / 255.0]
            }
        }
    }
}

/// Render straight BGRA8 into a tightly packed caller buffer. The mode is 0 for a single
/// gradient, 1 for a wash over an optional second gradient and black, or 2 for an alpha
/// mask made from the product of two fades. Returns 1 on success and 0 for invalid input.
///
/// # Safety
/// `top` and non-null `under`, including their stop arrays, must be valid for reads.
/// `destination` must reference `len` writable bytes that do not alias the input.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn bale_ui_gradient_render(
    width: u32,
    height: u32,
    mode: u32,
    top: *const Gradient,
    under: *const Gradient,
    destination: *mut u8,
    len: usize,
) -> u32 {
    if destination.is_null()
        || !(1..=960).contains(&width)
        || !(1..=540).contains(&height)
        || len != (width * height * 4) as usize
    {
        return 0;
    }
    let mode = match mode {
        0 => Output::Gradient,
        1 => Output::Opaque,
        2 => Output::Mask,
        _ => return 0,
    };
    let read = |raw: &'_ Gradient| {
        if raw.stops.is_null() || !(1..=16).contains(&raw.count) {
            return None;
        }
        let stops = unsafe { std::slice::from_raw_parts(raw.stops, raw.count) };
        Ramp::new(raw.start, raw.end, stops)
    };
    let Some(top) = (unsafe { top.as_ref() }).and_then(read) else {
        return 0;
    };
    let under = if let Some(raw) = unsafe { under.as_ref() } {
        let Some(under) = read(raw) else { return 0 };
        Some(under)
    } else {
        None
    };
    let pixels = unsafe { std::slice::from_raw_parts_mut(destination, len) };
    render(width, height, mode, &top, under.as_ref(), pixels);
    1
}

fn render(
    width: u32,
    height: u32,
    mode: Output,
    top: &Ramp<'_>,
    under: Option<&Ramp<'_>>,
    pixels: &mut [u8],
) {
    let step_x = 1.0 / width as f32;
    let step_y = 1.0 / height as f32;
    for (y, row) in pixels.chunks_exact_mut(width as usize * 4).enumerate() {
        let v = (y as f32 + 0.5) * step_y;
        for (x, pixel) in row.as_chunks_mut::<4>().0.iter_mut().enumerate() {
            let u = (x as f32 + 0.5) * step_x;
            let threshold = r2_threshold(x as u32, y as u32);
            let color = mode.sample(top, under, u, v);
            // Use the same threshold in all channels to avoid tinting neutral gradients.
            for (sample, value) in pixel.iter_mut().zip(color) {
                *sample = (value + threshold) as u8;
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn stop(offset: f32, bgra: [f32; 4]) -> Stop {
        Stop { offset, bgra }
    }

    #[test]
    fn projects_diagonal_and_interpolates_in_encoded_srgb() {
        let stops = [
            stop(0.25, [4., 12., 21., 255.]),
            stop(0.75, [8., 24., 27., 255.]),
        ];
        let ramp = Ramp::new([1., 0.], [0., 1.], &stops).unwrap();
        assert_eq!(ramp.sample(1., 0.), stops[0].bgra);
        assert_eq!(ramp.sample(0., 1.), stops[1].bgra);
        assert_eq!(ramp.sample(0.8, 0.8), [6., 18., 24., 255.]);
        assert_eq!(ramp.sample(0.5, 0.), stops[0].bgra);
    }

    #[test]
    fn composites_washes_and_multiplies_mask_coverage_before_quantizing() {
        let fade = [
            stop(0., [10., 30., 100., 255.]),
            stop(1., [10., 30., 100., 0.]),
        ];
        let base = [stop(0., [40., 60., 80., 127.5])];
        let top = Ramp::new([0., 0.], [1., 0.], &fade).unwrap();
        let under = Ramp::new([0., 0.], [0., 1.], &base).unwrap();
        assert_eq!(
            Output::Opaque.sample(&top, Some(&under), 0.5, 0.5),
            [15., 30., 70., 255.]
        );
        assert_eq!(
            Output::Mask.sample(&top, Some(&under), 0.5, 0.5),
            [255., 255., 255., 63.75]
        );
    }

    #[test]
    fn dithering_stays_within_one_level_without_shifting_dark_ramps_or_mask_alpha() {
        let stops = [
            stop(0., [4.41, 9.2, 18.5, 250.]),
            stop(0.45, [4.9, 10.4, 18.9, 127.5]),
            stop(1., [5.33, 12.15, 20.7, 0.]),
        ];
        let ramp = Ramp::new([1., 0.], [0., 1.], &stops).unwrap();
        let width = 480;
        let height = 270;
        let mut pixels = vec![0; (width * height * 4) as usize];
        for mode in [Output::Gradient, Output::Opaque, Output::Mask] {
            render(width, height, mode, &ramp, Some(&ramp), &mut pixels);
            let mut sums = [0.0; 4];
            for (i, sample) in pixels.as_chunks::<4>().0.iter().enumerate() {
                let x = ((i % width as usize) as f32 + 0.5) / width as f32;
                let y = ((i / width as usize) as f32 + 0.5) / height as f32;
                let exact = mode.sample(&ramp, Some(&ramp), x, y);
                for c in 0..4 {
                    let error = f32::from(sample[c]) - exact[c];
                    assert!(error.abs() <= 1.0, "pixel {i} channel {c}: {error}");
                    sums[c] += f64::from(error);
                }
            }
            for sum in sums {
                assert!((sum / f64::from(width * height)).abs() < 0.003);
            }
        }
    }
}
