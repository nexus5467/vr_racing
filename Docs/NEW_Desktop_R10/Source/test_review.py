"""Test the offline R10 review in Chrome. Use --fixtures while the R10 films export."""

import argparse
from pathlib import Path
import os
import shutil
from tempfile import TemporaryDirectory

from playwright.sync_api import expect, sync_playwright


HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / 'VR_Art'
REVIEW = ART / 'R10_NEW'
CAMERAS = ('Head', 'Rim', 'Front', 'Rear', 'Light', 'Side', 'Cabin', 'Near')
FILMS = ('Cockpit', 'Chase')


def link_or_copy(source, destination):
    try:
        os.link(source, destination)
    except OSError:
        shutil.copyfile(source, destination)


def stage_fixtures(folder):
    frames = folder / 'Frames'
    frames.mkdir()
    shutil.copyfile(REVIEW / 'Review.html', folder / 'Review.html')
    for frame in (REVIEW / 'Frames').glob('*.jpg'):
        link_or_copy(frame, frames / frame.name)
    for film in FILMS:
        link_or_copy(
            ART / 'R09_NEW' / f'NEW_R09_{film}_60s.mp4',
            folder / f'NEW_R10_{film}_60s.mp4',
        )
    return folder / 'Review.html'


def wait_for_frame(page, selector, name):
    page.wait_for_function(
        '''([selector, name]) => {
            const image = document.querySelector(selector);
            return image?.currentSrc.endsWith('/' + name) && image.complete &&
                image.naturalWidth === 1280 && image.naturalHeight === 720;
        }''',
        arg=[selector, name],
    )


def check_cameras(page, mobile):
    for camera in CAMERAS:
        if mobile:
            page.locator('#camera').select_option(camera)
        else:
            button = page.locator(f'button[data-camera="{camera}"]')
            button.click()
            expect(button).to_have_attribute('aria-pressed', 'true')
        for version in ('before', 'after'):
            frame = f'{version}{camera}.jpg'
            wait_for_frame(page, f'#{version}', frame)
            expect(page.locator(f'#{version}-link')).to_have_attribute('href', f'Frames/{frame}')


def check_comparison(page, context, mobile):
    stage = page.locator('#stage')
    slider = page.locator('#divider')
    slider.press('ArrowRight')
    expect(slider).to_have_value('51')
    stage.scroll_into_view_if_needed()
    box = stage.bounding_box()
    assert box and abs(box['width'] / box['height'] - 16 / 9) < 0.02
    y = box['y'] + box['height'] / 2
    start = box['x'] + box['width'] * 0.51
    end = box['x'] + box['width'] * 0.72
    if mobile:
        touch = context.new_cdp_session(page)
        try:
            touch.send('Input.dispatchTouchEvent', {
                'type': 'touchStart', 'touchPoints': [{'x': start, 'y': y}],
            })
            touch.send('Input.dispatchTouchEvent', {
                'type': 'touchMove', 'touchPoints': [{'x': end, 'y': y}],
            })
            touch.send('Input.dispatchTouchEvent', {'type': 'touchEnd', 'touchPoints': []})
        finally:
            touch.detach()
    else:
        page.mouse.move(start, y)
        page.mouse.down()
        page.mouse.move(end, y, steps=6)
        page.mouse.up()
    expect(slider).to_have_value('72')
    expect(page.locator('#before')).to_have_css('clip-path', 'inset(0px 28% 0px 0px)')

    for version, other in (('before', 'after'), ('after', 'before')):
        page.locator(f'button[data-mode="{version}"]').click()
        expect(page.locator(f'#{version}')).to_be_visible()
        expect(page.locator(f'#{version}')).to_have_css('clip-path', 'none')
        expect(page.locator(f'#{other}')).to_be_hidden()
        expect(stage.locator('.divider')).to_be_hidden()
    page.locator('button[data-mode="split"]').click()
    expect(stage.locator('.divider')).to_be_visible()
    expect(slider).to_have_value('72')


def check_films(page):
    if page.locator('#arch-top').count():
        close=page.locator('#close video')
        close.scroll_into_view_if_needed()
        page.wait_for_function('document.querySelector("#close video").duration===15')
        close.evaluate("async v=>{v.muted=true;v.currentTime=6;await v.play();v.pause()}")
        page.locator('#close input').press('ArrowRight')
        expect(page.locator('#close input')).to_have_value('37')
    for film in FILMS:
        filename = f'NEW_R10_{film}_60s.mp4'
        video = page.locator(f'video[src="{filename}"]')
        video.scroll_into_view_if_needed()
        assert video.evaluate('v => v.controls && v.playsInline && v.paused')
        metadata = video.evaluate('''v => new Promise((resolve, reject) => {
            v.addEventListener('loadedmetadata', () => resolve([v.duration, v.videoWidth, v.videoHeight]), {once: true});
            v.addEventListener('error', () => reject(new Error(v.error.message)), {once: true});
            v.preload = 'metadata';
            v.load();
        })''')
        duration, width, height = metadata
        assert abs(duration - 60) < 0.5 and width > 0 and height > 0, (filename, metadata)
        video.evaluate('''async v => {
            v.muted = true;
            v.currentTime = 15;
            await v.play();
        }''')
        page.wait_for_function(
            '''src => {
                const v = document.querySelector(`video[src="${src}"]`);
                return v.currentTime > 15.1 && v.readyState >= 2 && !v.paused;
            }''',
            arg=filename,
        )
        video.evaluate("v => { v.pause(); v.preload = 'none'; v.load(); }")


def check_viewport(browser, review_file, width, height, fixtures):
    mobile = width == 390
    context = browser.new_context(
        viewport={'width': width, 'height': height},
        has_touch=mobile,
        is_mobile=mobile,
        offline=True,
    )
    try:
        page = context.new_page()
        page.set_default_timeout(8000)
        errors = []
        remote_requests = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.on('request', lambda request: remote_requests.append(request.url)
                if request.url.startswith(('http://', 'https://')) else None)
        page.goto(review_file.as_uri(), wait_until='load')
        expect(page.get_by_role('heading', name='812 近景审片')).to_be_visible()
        check_cameras(page, mobile)
        check_comparison(page, context, mobile)
        for name in ('afterSettled.jpg', 'afterInspect.jpg'):
            selector = f'#mirrors img[src="Frames/{name}"]'
            page.locator(selector).scroll_into_view_if_needed()
            wait_for_frame(page, selector, name)
        check_films(page)
        assert page.locator('.tile img, .tile video').evaluate_all('''elements => elements.every(element => {
            const { width, height } = element.getBoundingClientRect();
            return Math.abs(width / height - 16 / 9) < 0.02;
        })''')
        page.reload(wait_until='load')
        for version in ('before', 'after'):
            wait_for_frame(page, f'#{version}', f'{version}Head.jpg')
        page.locator('#mirrors img').evaluate_all('''images => Promise.all(images.map(image => {
            image.loading = 'eager';
            return image.decode();
        }))''')
        page.evaluate('window.scrollTo(0, 0)')
        assert page.evaluate('document.documentElement.scrollWidth === innerWidth')
        assert not remote_requests, remote_requests
        assert not errors, errors
        label = 'fixtures' if fixtures else 'r10'
        output = HERE / f'review_{label}_{width}.png'
        page.screenshot(path=output, full_page=True)
        print(f'Chrome {width}×{height} passed ({label}) — {output.name}', flush=True)
    finally:
        context.close()


def run(review_file, fixtures):
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(channel='chrome', headless=True, args=['--mute-audio'])
        try:
            for width, height in ((1440, 900), (390, 844)):
                check_viewport(browser, review_file, width, height, fixtures)
        finally:
            browser.close()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--fixtures', action='store_true', help='Stage R10 screenshots with R09 films in a temporary directory.')
    args = parser.parse_args()
    if args.fixtures:
        print('Fixture run uses the R10 frames and two R09 films.', flush=True)
        with TemporaryDirectory(prefix='review-r10-') as temporary:
            run(stage_fixtures(Path(temporary)), fixtures=True)
    else:
        missing = [film for film in FILMS if not (REVIEW / f'NEW_R10_{film}_60s.mp4').is_file()]
        if missing:
            parser.exit(1, f'R10 MP4 files missing: {", ".join(missing)}. Use --fixtures for an interim run.\n')
        run(REVIEW / 'Review.html', fixtures=False)
