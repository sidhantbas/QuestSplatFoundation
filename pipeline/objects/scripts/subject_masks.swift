// subject_masks: on-device subject segmentation with Apple Vision (no downloads, no third-party code).
//   swiftc -O scripts/subject_masks.swift -o tools/subject_masks
//   tools/subject_masks <images_dir> <out_masks_dir> [px py]   (px, py: normalized point on the subject, 0..1, origin top-left; default 0.5 0.5)
// For every image, runs VNGenerateForegroundInstanceMaskRequest (the "lift subject" model) and writes an 8-bit PNG
// mask (255 = subject) at the image's resolution. Instance choice: the instance under (px, py); if no instance covers
// that point, the instance whose mask centroid is closest to it. Prints one line per image: name, instances, coverage.
import AppKit
import CoreImage
import Foundation
import Vision

let args = CommandLine.arguments
guard args.count >= 3 else {
    print("usage: subject_masks <images_dir> <out_dir> [px py]"); exit(2)
}
let inDir = URL(fileURLWithPath: args[1]), outDir = URL(fileURLWithPath: args[2])
let px = args.count >= 5 ? Double(args[3])! : 0.5, py = args.count >= 5 ? Double(args[4])! : 0.5
try? FileManager.default.createDirectory(at: outDir, withIntermediateDirectories: true)
let exts: Set<String> = ["jpg", "jpeg", "png", "heic"]
let files = try FileManager.default.contentsOfDirectory(at: inDir, includingPropertiesForKeys: nil)
    .filter { exts.contains($0.pathExtension.lowercased()) }.sorted { $0.lastPathComponent < $1.lastPathComponent }
let ctx = CIContext()

func writeMask(_ buf: CVPixelBuffer, width: Int, height: Int, to url: URL) {
    // buf: one-component float mask at model resolution -> scale to image size, write 8-bit grey PNG
    var ci = CIImage(cvPixelBuffer: buf)
    ci = ci.transformed(by: CGAffineTransform(scaleX: CGFloat(width) / ci.extent.width, y: CGFloat(height) / ci.extent.height))
    guard let cg = ctx.createCGImage(ci, from: CGRect(x: 0, y: 0, width: width, height: height),
                                     format: .L8, colorSpace: CGColorSpaceCreateDeviceGray()) else { return }
    let rep = NSBitmapImageRep(cgImage: cg)
    try? rep.representation(using: .png, properties: [:])?.write(to: url)
}

for f in files {
    guard let src = CGImageSourceCreateWithURL(f as CFURL, nil),
          let img = CGImageSourceCreateImageAtIndex(src, 0, nil) else { print("\(f.lastPathComponent) unreadable"); continue }
    let req = VNGenerateForegroundInstanceMaskRequest()
    let handler = VNImageRequestHandler(cgImage: img, options: [:])
    do { try handler.perform([req]) } catch { print("\(f.lastPathComponent) failed: \(error)"); continue }
    let name = f.deletingPathExtension().lastPathComponent + ".png"
    guard let obs = req.results?.first, !obs.allInstances.isEmpty else {
        // no subject found: write an empty mask so the frame is visibly flagged
        let empty = CVPixelBuffer?.none
        _ = empty
        print("\(f.lastPathComponent) instances=0 coverage=0.000"); continue
    }
    // instance label map at model resolution
    let labels = obs.instanceMask
    CVPixelBufferLockBaseAddress(labels, .readOnly)
    let lw = CVPixelBufferGetWidth(labels), lh = CVPixelBufferGetHeight(labels), stride = CVPixelBufferGetBytesPerRow(labels)
    let base = CVPixelBufferGetBaseAddress(labels)!.assumingMemoryBound(to: UInt8.self)
    let qx = min(lw - 1, max(0, Int(px * Double(lw)))), qy = min(lh - 1, max(0, Int(py * Double(lh))))
    var chosen = Int(base[qy * stride + qx])
    if chosen == 0 {
        var sums = [Int: (Double, Double, Double)]()
        for y in 0..<lh { for x in 0..<lw { let l = Int(base[y * stride + x]); if l > 0 { let s = sums[l] ?? (0, 0, 0); sums[l] = (s.0 + Double(x), s.1 + Double(y), s.2 + 1) } } }
        chosen = sums.min { a, b in
            let da = pow(a.value.0 / a.value.2 - Double(qx), 2) + pow(a.value.1 / a.value.2 - Double(qy), 2)
            let db = pow(b.value.0 / b.value.2 - Double(qx), 2) + pow(b.value.1 / b.value.2 - Double(qy), 2)
            return da < db }?.key ?? 0
    }
    CVPixelBufferUnlockBaseAddress(labels, .readOnly)
    do {
        let mask = try obs.generateScaledMaskForImage(forInstances: IndexSet(integer: chosen), from: handler)
        writeMask(mask, width: img.width, height: img.height, to: outDir.appendingPathComponent(name))
        // coverage (fraction of image) for the log
        CVPixelBufferLockBaseAddress(mask, .readOnly)
        let mw = CVPixelBufferGetWidth(mask), mh = CVPixelBufferGetHeight(mask), ms = CVPixelBufferGetBytesPerRow(mask)
        let mb = CVPixelBufferGetBaseAddress(mask)!.assumingMemoryBound(to: Float32.self)
        var on = 0
        for y in Swift.stride(from: 0, to: mh, by: 4) { for x in Swift.stride(from: 0, to: mw, by: 4) { if mb[y * (ms / 4) + x] > 0.5 { on += 1 } } }
        CVPixelBufferUnlockBaseAddress(mask, .readOnly)
        let cov = Double(on) / Double((mh / 4) * (mw / 4))
        print(String(format: "%@ instances=%d chosen=%d coverage=%.3f", f.lastPathComponent, obs.allInstances.count, chosen, cov))
    } catch { print("\(f.lastPathComponent) mask failed: \(error)") }
}
